import { useRequest } from "../api/useRequest";
import { decide, type Decision, type Outcome } from "../api/work";
import { useWorkspace } from "../workspace";

/** Sends what the founder decided about an outcome. */
export function useDecide(outcome: Outcome) {
  const { organization } = useWorkspace();
  return useRequest((id, decision: Decision) =>
    decide({ organizationId: organization.id, outcomeId: outcome.id, id }, decision),
  );
}
