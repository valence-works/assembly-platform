import type { Project } from "../api/organization";
import { useRequest } from "../api/useRequest";
import { type HistoryEntry, stateOutcome } from "../api/work";
import { ErrorNote, Status } from "../ui/parts";
import { useWorkspace } from "../workspace";

interface Props {
  entry: HistoryEntry;
  project: Project;
  isStarted: boolean;
}

export function Thought({ entry, project, isStarted }: Props) {
  const { organization } = useWorkspace();
  const statement = entry.text ?? "";
  const start = useRequest((id) =>
    stateOutcome(organization.id, id, { projectId: project.id, statement }),
  );

  return (
    <>
      <div className="mine words">{statement}</div>
      {!isStarted && (
        <div className="theirs">
          <div className="row wrap">
            <Status tone="idle">Kept, nothing started</Status>
            <button
              className="button"
              disabled={start.isPending}
              onClick={() => start.mutate(undefined)}
            >
              Start on it
            </button>
            <ErrorNote error={start.error} />
          </div>
        </div>
      )}
    </>
  );
}
