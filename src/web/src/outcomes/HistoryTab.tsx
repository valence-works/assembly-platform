import type { Outcome } from "../api/work";
import { ErrorNote } from "../ui/parts";
import { Events } from "./Events";
import { useHappened } from "./useHappened";

export function HistoryTab({ outcome }: { outcome: Outcome }) {
  const { history, sessions, error } = useHappened(outcome);

  return (
    <>
      <ErrorNote error={error} />
      <Events history={history} sessions={sessions} tasks={outcome.tasks} />
    </>
  );
}
