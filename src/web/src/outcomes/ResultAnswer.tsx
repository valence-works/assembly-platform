import { useState } from "react";
import type { Decision, Outcome } from "../api/work";
import { linkTo } from "../route";
import { formatMoment } from "../ui/format";
import { ErrorNote, Status } from "../ui/parts";
import { useWorkspace } from "../workspace";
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
    return <DeliveryProblem outcome={outcome} />;
  }

  return needsYou === "JudgeResult" ? <Judge outcome={outcome} /> : <Underway outcome={outcome} />;
}

function Judge({ outcome }: { outcome: Outcome }) {
  const [answer, setAnswer] = useState<"change" | "reject">();
  const decide = useDecide(outcome);
  const commit = outcome.resultCommit;
  const isMergedByAssembly = outcome.merging !== "ByFounder" && outcome.delivery?.pullRequestUrl;
  if (answer) {
    return <Explain outcome={outcome} answer={answer} onBack={() => setAnswer(undefined)} />;
  }

  return (
    <>
      <h2>Is this what you wanted?</h2>
      <button
        className="button primary"
        disabled={decide.isPending}
        onClick={() => decide.mutate({ kind: "Accept", commit })}
      >
        {isMergedByAssembly ? "Accept and merge" : "Accept"}
      </button>
      <p className="soft small">
        {isMergedByAssembly ? "Assembly merges it for you." : "You merge it yourself after this."}
      </p>
      <button className="button" onClick={() => setAnswer("change")}>
        Ask for changes
      </button>
      <button className="button" onClick={() => setAnswer("reject")}>
        Reject
      </button>
      <ErrorNote error={decide.error} />
      <p className="soft small">
        Your answer is for version <span className="mono">{commit?.slice(0, 7)}</span>.
      </p>
    </>
  );
}

interface ExplainProps {
  outcome: Outcome;
  answer: "change" | "reject";
  onBack: () => void;
}

function Explain({ outcome, answer, onBack }: ExplainProps) {
  const [words, setWords] = useState("");
  const decide = useDecide(outcome);
  const { leadOf } = useDescribe();
  const leadName = leadOf(outcome.projectId)?.name ?? "the lead";
  const isChange = answer === "change";
  const decision: Decision = isChange
    ? { kind: "AskForChanges", commit: outcome.resultCommit, words }
    : { kind: "Reject", words: words || null };

  return (
    <>
      <h2>{isChange ? "What should change?" : "Reject this result?"}</h2>
      {!isChange && <p>Work on this outcome stops for good. The history is kept.</p>}
      <label className="stack">
        <span className="soft small">
          {isChange ? `${leadName} gets your words as you write them.` : "Why? Optional."}
        </span>
        <textarea
          className="field"
          rows={5}
          value={words}
          onChange={(event) => setWords(event.target.value)}
        />
      </label>
      <button
        className={isChange ? "button primary" : "button danger"}
        disabled={decide.isPending || (isChange && !words.trim())}
        onClick={() => decide.mutate(decision)}
      >
        {isChange ? `Send to ${leadName}` : "Reject"}
      </button>
      <button className="button" onClick={onBack}>
        Back
      </button>
      <ErrorNote error={decide.error} />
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
