import type { Outcome } from "../api/work";
import { sumCaps } from "../outcomes/describeOutcome";
import { Place } from "../outcomes/glance";
import { useDecide } from "../outcomes/useDecide";
import { useDescribe } from "../outcomes/useDescribe";
import { useTasks } from "../outcomes/useTasks";
import { formatMoney } from "../ui/format";
import { ErrorNote } from "../ui/parts";
import { AnswerForm } from "./AnswerForm";

/** A plan that waits for the founder. */
export function PlanCard({ outcome }: { outcome: Outcome }) {
  const { leadOf } = useDescribe();
  const { data: tasks = [] } = useTasks(outcome.id);
  const decide = useDecide(outcome);
  const { planNumber, wait } = outcome;
  const leadName = leadOf(outcome.projectId)?.name ?? "The lead";

  return (
    <div className="theirs calm">
      <ol className="plan">
        {tasks.map(({ id, title, check }) => (
          <li key={id}>
            <h3>{title}</h3>
            <p className="soft">Done means: {check}</p>
          </li>
        ))}
      </ol>
      <div className="plan-cost soft small">
        Costs {formatMoney(sumCaps(tasks))} at most, on top of planning.{" "}
        {wait && `It starts later: ${wait.reason}`} <Place outcome={outcome} />
      </div>
      <div>
        <button
          className="button primary"
          disabled={decide.isPending}
          onClick={() => decide.mutate({ kind: "ApprovePlan", planNumber })}
        >
          Start this plan
        </button>
      </div>
      <AnswerForm
        label={`Or tell ${leadName} what to change`}
        button="Ask for another plan"
        isBusy={decide.isPending}
        onSend={(words) => decide.mutate({ kind: "ChangePlan", planNumber, words })}
      />
      <ErrorNote error={decide.error} />
    </div>
  );
}
