import type { Outcome } from "../api/work";
import { linkTo } from "../route";
import { findAgent, findLead, useWorkspace } from "../workspace";
import { type Context, describeOutcome } from "./describeOutcome";

/** What pages need to speak about the outcomes of this organization. */
export function useDescribe() {
  const workspace = useWorkspace();
  const nameOf = (agentId: string) => findAgent(workspace, agentId).name;
  const leadOf = (projectId: string) => {
    const project = workspace.projects.find(({ id }) => id === projectId);
    return project && findLead(workspace, project);
  };
  const describe = (outcome: Outcome) => {
    const leadName = leadOf(outcome.projectId)?.name ?? "The lead";
    return describeOutcome(outcome, {
      nameOf,
      leadName,
      isPaused: workspace.isPaused,
    } satisfies Context);
  };

  return { nameOf, leadOf, describe };
}

/** The page of an outcome, or a part of it. */
export function useOutcomeLink() {
  const { organization } = useWorkspace();
  return ({ id, projectId }: Pick<Outcome, "id" | "projectId">, ...parts: string[]) =>
    linkTo(organization.id, projectId, "outcomes", id, ...parts);
}
