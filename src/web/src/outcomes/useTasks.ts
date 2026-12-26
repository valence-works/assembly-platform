import { useQuery } from "@tanstack/react-query";
import { listTasks } from "../api/work";
import { refreshInterval, useWorkspace } from "../workspace";

export function useTasks(outcomeId: string) {
  const { organization } = useWorkspace();
  return useQuery({
    queryKey: ["tasks", outcomeId],
    queryFn: () => listTasks({ organizationId: organization.id, outcomeId }),
    refetchInterval: refreshInterval,
  });
}
