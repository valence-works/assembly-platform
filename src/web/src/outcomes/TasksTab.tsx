import type { Outcome } from "../api/work";
import { Icon } from "../ui/Icon";
import { Status } from "../ui/parts";
import { taskStates } from "./describeOutcome";
import { useDescribe, useOutcomeLink } from "./useDescribe";

export function TasksTab({ outcome }: { outcome: Outcome }) {
  const { nameOf } = useDescribe();
  const link = useOutcomeLink();
  const { tasks, needsYou, obstacle } = outcome;

  return (
    <div className="rows">
      {tasks.length === 0 && <p className="soft">There is no plan yet.</p>}
      {tasks.map(({ id, title, state, agentId }) => (
        <a key={id} href={link(outcome, "tasks", id)}>
          <span>
            <h3>{title}</h3>
            <span className="soft">
              {agentId ? `With ${nameOf(agentId)}` : "Not handed to anybody yet"}
            </span>
          </span>
          {needsYou && obstacle?.taskId === id ? (
            <Status tone="you">Needs you</Status>
          ) : (
            <Status tone={taskStates[state].tone}>{taskStates[state].label}</Status>
          )}
          <Icon name="open" />
        </a>
      ))}
    </div>
  );
}
