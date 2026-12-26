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
  const leadName = useDescribe().leadOf(outcome.projectId)?.name ?? "The lead";
  const { steps, isShown, error } = usePlan(outcome);
  const decide = useDecide(outcome);
  const { planNumber, wait } = outcome;

  return (
    <div className="theirs calm">
      <ol className="plan">
        {steps.map(({ id, title, check }) => (
          <li key={id}>
            <h3>{title}</h3>
            <p className="soft">Done means: {check}</p>
          </li>
        ))}
      </ol>
      <div className="plan-cost soft small">
        {isShown &&
          `Its caps add up to ${formatMoney(sumCaps(steps))}, on top of planning. A cap is only raised as your rules allow. `}
        {wait && `It starts later: ${wait.reason}`} <Place outcome={outcome} />
      </div>
      <div>
        <button
          className="button primary"
          disabled={decide.isPending || !isShown}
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
      <ErrorNote error={decide.error ?? error} />
    </div>
  );
}

function usePlan(outcome: Outcome) {
  const { data: tasks = [], error } = useTasks(outcome.id);
  // Work that passed stays in the outcome when a new plan is made for the rest.
  const planned = outcome.tasks.filter(({ state }) => state !== "Passed");
  const steps = tasks.filter(({ id }) => planned.some((task) => task.id === id));
  // Nobody should approve what they cannot see.
  const isShown = steps.length > 0 && steps.length === planned.length;
  return { steps, isShown, error };
}
