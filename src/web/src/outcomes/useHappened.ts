import { useQuery } from "@tanstack/react-query";
import { listHistory, listSessions, type Outcome } from "../api/work";
import { refreshInterval, useWorkspace } from "../workspace";

/** What happened in an outcome, and which agents were started for it. */
export function useHappened({ id }: Outcome) {
  const { organization } = useWorkspace();
  const address = { organizationId: organization.id, outcomeId: id };
  const history = useQuery({
    queryKey: ["history", id],
    queryFn: () => listHistory(address),
    refetchInterval: refreshInterval,
  });
  const sessions = useQuery({
    queryKey: ["sessions", id],
    queryFn: () => listSessions(address),
    refetchInterval: refreshInterval,
  });
  return {
    history: history.data ?? [],
    sessions: sessions.data ?? [],
    error: history.error ?? sessions.error,
  };
}
