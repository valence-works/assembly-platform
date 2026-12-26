import type { Project } from "../api/organization";
import { linkTo, useRoute } from "../route";
import { BackLink, ErrorNote } from "../ui/parts";
import { useOutcomes, useWorkspace } from "../workspace";
import { OutcomePage } from "./OutcomePage";
import { OutcomesPage } from "./OutcomesPage";
import { TaskPage } from "./TaskPage";

/** The outcomes of a project, one of them, or one of its tasks. */
export function OutcomePages({ project }: { project: Project }) {
  const { organization } = useWorkspace();
  const { data, error } = useOutcomes(organization.id);
  const [, , , outcomeId, tab, taskId] = useRoute();
  const outcomes = data?.filter(({ projectId }) => projectId === project.id);
  if (!outcomeId) {
    return <OutcomesPage project={project} outcomes={outcomes} error={error} />;
  }

  const outcome = outcomes?.find(({ id }) => id === outcomeId);
  if (!outcome) {
    return (
      <main className="page">
        <BackLink to={linkTo(organization.id, project.id, "outcomes")}>Outcomes</BackLink>
        <ErrorNote error={error} />
        {outcomes && <h1>There is no such outcome</h1>}
      </main>
    );
  }

  return taskId ? (
    <TaskPage key={taskId} outcome={outcome} taskId={taskId} />
  ) : (
    <OutcomePage key={outcome.id} project={project} outcome={outcome} tab={tab} />
  );
}
