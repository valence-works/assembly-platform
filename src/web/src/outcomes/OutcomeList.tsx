import type { Outcome } from "../api/work";
import { linkTo } from "../route";
import { Status } from "../ui/parts";
import { useWorkspace } from "../workspace";
import { hasCurrentResult, type Stage } from "./describeOutcome";
import { Place, Progress, Team } from "./glance";
import { useDescribe, useOutcomeLink } from "./useDescribe";

const groups: [name: string, stage: Stage][] = [
  ["In progress", "running"],
  ["Up next", "next"],
  ["Finished", "done"],
];

export function OutcomeList({ outcomes }: { outcomes: Outcome[] }) {
  const { describe } = useDescribe();
  const waiting = outcomes.filter(({ needsYou }) => needsYou);

  return (
    <>
      {waiting.length > 0 && (
        <section className="call needs-you" aria-label="Needs you">
          {waiting.map((outcome) => (
            <WaitingOutcome key={outcome.id} outcome={outcome} />
          ))}
        </section>
      )}
      {groups.map(([name, stage]) => {
        const items = outcomes.filter((outcome) => describe(outcome).stage === stage);
        return (
          items.length > 0 && (
            <section key={name} className="group">
              <h2>{name}</h2>
              {items.map((outcome) => (
                <OutcomeRow key={outcome.id} outcome={outcome} />
              ))}
            </section>
          )
        );
      })}
    </>
  );
}

function OutcomeRow({ outcome }: { outcome: Outcome }) {
  const { describe } = useDescribe();
  const link = useOutcomeLink();
  const { tone, label, now } = describe(outcome);

  return (
    <a className="outcome" href={link(outcome)}>
      <span>
        <h3 className="clamp">{outcome.statement}</h3>
        <span className="soft clamp">{now}</span>
      </span>
      <Place outcome={outcome} />
      <Progress outcome={outcome} />
      <Team outcome={outcome} />
      <Status tone={tone}>{label}</Status>
    </a>
  );
}

function WaitingOutcome({ outcome }: { outcome: Outcome }) {
  const { organization } = useWorkspace();
  const { describe } = useDescribe();
  const link = useOutcomeLink();
  const isInChat = outcome.needsYou === "AnswerQuestion" || outcome.needsYou === "JudgePlan";
  const page = hasCurrentResult(outcome) ? "See the result" : "Decide";

  return (
    <div className="row apart wrap">
      <div className="wide">
        <h3>{describe(outcome).now}</h3>
        <p className="soft clamp">{outcome.statement}</p>
      </div>
      <a
        className="button"
        href={isInChat ? linkTo(organization.id, outcome.projectId, "chat") : link(outcome)}
      >
        {isInChat ? "Answer in chat" : page}
      </a>
    </div>
  );
}
