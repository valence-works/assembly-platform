import { type ReactNode, useState } from "react";
import type { Outcome } from "../api/work";
import { linkTo } from "../route";
import { formatMoment } from "../ui/format";
import { ErrorNote, Status } from "../ui/parts";
import { useWorkspace } from "../workspace";
import { Explain } from "./Explain";
import { useDecide } from "./useDecide";
import { useDescribe } from "./useDescribe";

/** What the founder can do with a result, or what became of it. */
export function ResultAnswer({ outcome }: { outcome: Outcome }) {
  const { state, needsYou, mergedAt } = outcome;
  if (mergedAt) {
    return <Merged outcome={outcome} mergedAt={mergedAt} />;
  }

  if (state === "Rejected") {
    return (
      <>
        <Status tone="idle">Rejected</Status>
        <h2>This outcome has stopped</h2>
        <p>Nothing was merged.</p>
      </>
    );
  }

  if (needsYou === "MergeResult") {
    return <ToMerge outcome={outcome} />;
  }

  if (needsYou === "SolveDelivery") {
    const problem = <DeliveryProblem outcome={outcome} />;
    return state === "Ready" ? (
      <WithObjections outcome={outcome}>{problem}</WithObjections>
    ) : (
      problem
    );
  }

  return needsYou === "JudgeResult" ? <Judge outcome={outcome} /> : <Underway outcome={outcome} />;
}

function Judge({ outcome }: { outcome: Outcome }) {
  const decide = useDecide(outcome);
  const { resultCommit: commit, isMergedByFounder, delivery } = outcome;

  return (
    <WithObjections outcome={outcome}>
      <h2>Is this what you wanted?</h2>
      {delivery?.problem && <p className="error">{delivery.problem}</p>}
      <button
        className="button primary"
        disabled={decide.isPending}
        onClick={() => decide.mutate({ kind: "Accept", commit })}
      >
        {isMergedByFounder ? "Accept" : "Accept and merge"}
      </button>
      <p className="soft small">
        {isMergedByFounder ? "You merge it yourself after this." : "Assembly merges it for you."}
      </p>
      <ErrorNote error={decide.error} />
    </WithObjections>
  );
}

/** Lets the founder say no to a result, next to what else they can do. */
function WithObjections({ outcome, children }: { outcome: Outcome; children: ReactNode }) {
  const [answer, setAnswer] = useState<"change" | "reject">();
  if (answer) {
    return <Explain outcome={outcome} answer={answer} onBack={() => setAnswer(undefined)} />;
  }

  return (
    <>
      {children}
      <button className="button" onClick={() => setAnswer("change")}>
        Ask for changes
      </button>
      <button className="button" onClick={() => setAnswer("reject")}>
        Reject
      </button>
      <p className="soft small">
        Your answer is for version <span className="mono">{outcome.resultCommit?.slice(0, 7)}</span>
        .
      </p>
    </>
  );
}

function ToMerge({ outcome: { delivery } }: { outcome: Outcome }) {
  return (
    <>
      <Status tone="good">Accepted</Status>
      <h2>Now merge it</h2>
      {delivery?.pullRequestUrl ? (
        <>
          <p>It isn’t merged yet. Your rules say you do that yourself.</p>
          <a className="button primary" href={delivery.pullRequestUrl}>
            Merge #{delivery.pullRequestNumber} in GitHub
          </a>
        </>
      ) : (
        <p>
          It isn’t merged yet. This repository is not on GitHub, so merge the branch{" "}
          <span className="mono">{delivery?.branch}</span> yourself.
        </p>
      )}
      <p className="soft small">Assembly notices by itself once you have.</p>
    </>
  );
}

function DeliveryProblem({ outcome: { delivery } }: { outcome: Outcome }) {
  return (
    <>
      <Status tone="you">Needs you</Status>
      <h2>It can’t be merged yet</h2>
      <p>{delivery?.problem}</p>
      {delivery?.pullRequestUrl && (
        <a className="button primary" href={delivery.pullRequestUrl}>
          Open #{delivery.pullRequestNumber} in GitHub
        </a>
      )}
      <p className="soft small">
        Assembly keeps trying, so nothing else is needed once it’s solved.
      </p>
    </>
  );
}

function Underway({ outcome }: { outcome: Outcome }) {
  const { describe } = useDescribe();
  const { tone, label, now } = describe(outcome);

  return (
    <>
      <Status tone={tone}>{label}</Status>
      <p>{now}</p>
    </>
  );
}

function Merged({ outcome, mergedAt }: { outcome: Outcome; mergedAt: string }) {
  const { organization } = useWorkspace();
  const { leadOf } = useDescribe();
  const leadName = leadOf(outcome.projectId)?.name;

  return (
    <>
      <Status tone="good">Merged {formatMoment(mergedAt)}</Status>
      <h2>It’s done</h2>
      {outcome.delivery?.pullRequestUrl && (
        <a className="button" href={outcome.delivery.pullRequestUrl}>
          Open #{outcome.delivery.pullRequestNumber} in GitHub
        </a>
      )}
      <a className="button" href={linkTo(organization.id, outcome.projectId, "chat")}>
        Tell {leadName ?? "your team"} what’s next
      </a>
    </>
  );
}
