import type { Outcome } from "../api/work";
import { formatRepository } from "../ui/format";
import { Mark } from "../ui/Mark";
import { findAgent, listRepositoriesOf, useWorkspace } from "../workspace";
import { taskStates } from "./describeOutcome";
import { useDescribe } from "./useDescribe";

/** How far an outcome is, as one bar for each task. */
export function Progress({ outcome: { tasks, needsYou, obstacle } }: { outcome: Outcome }) {
  const passed = tasks.filter(({ state }) => state === "Passed").length;
  const label = tasks.length
    ? `${String(passed)} of ${String(tasks.length)} tasks done`
    : "Not planned yet";

  return (
    <span className="segments" role="img" aria-label={label} title={label}>
      {tasks.map(({ id, state }) => (
        <span
          key={id}
          className={needsYou && obstacle?.taskId === id ? "you" : taskStates[state].tone}
        />
      ))}
    </span>
  );
}

/** Who works on an outcome. Before anybody does, that is the lead. */
export function Team({ outcome }: { outcome: Outcome }) {
  const workspace = useWorkspace();
  const { leadOf } = useDescribe();
  const ids = new Set(outcome.tasks.flatMap(({ agentId }) => agentId ?? []));
  const lead = leadOf(outcome.projectId);
  const agents = ids.size ? [...ids].map((id) => findAgent(workspace, id)) : lead ? [lead] : [];

  return (
    <span className="marks">
      {agents.map((agent) => (
        <Mark key={agent.id} agent={agent} size="tiny" />
      ))}
    </span>
  );
}

/** The repository an outcome works in, when its project has more than one. */
export function Place({ outcome }: { outcome: Outcome }) {
  const repositories = listRepositoriesOf(useWorkspace(), outcome.projectId);
  const repository = repositories.find(({ id }) => id === outcome.repositoryId);

  return (
    <span className="mono soft place">
      {repositories.length > 1 && repository && formatRepository(repository.url)}
    </span>
  );
}
