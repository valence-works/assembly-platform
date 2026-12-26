import type { Outcome } from "../api/work";
import type { Stage } from "./describeOutcome";
import { Place, Progress, Team } from "./glance";
import { useDescribe, useOutcomeLink } from "./useDescribe";

const lanes: [name: string, stage: Stage][] = [
  ["Up next", "next"],
  ["In progress", "running"],
  ["Needs you", "you"],
  ["Done", "done"],
];

export function OutcomeBoard({ outcomes }: { outcomes: Outcome[] }) {
  const { describe } = useDescribe();

  return (
    <>
      <p className="soft" style={{ marginTop: 12 }}>
        Cards move when the work does.
      </p>
      <div className="board">
        {lanes.map(([name, stage]) => {
          const items = outcomes.filter((outcome) => describe(outcome).stage === stage);
          return (
            <section key={name} className="lane">
              <h2>
                {name} <span className="soft">{items.length}</span>
              </h2>
              {items.map((outcome) => (
                <Card key={outcome.id} outcome={outcome} />
              ))}
            </section>
          );
        })}
      </div>
    </>
  );
}

function Card({ outcome }: { outcome: Outcome }) {
  const { describe } = useDescribe();
  const link = useOutcomeLink();

  return (
    <a className={outcome.needsYou ? "card you" : "card"} href={link(outcome)}>
      <h3 className="clamp">{outcome.statement}</h3>
      <span className="soft small clamp">{describe(outcome).now}</span>
      <Place outcome={outcome} />
      <Progress outcome={outcome} />
      <Team outcome={outcome} />
    </a>
  );
}
