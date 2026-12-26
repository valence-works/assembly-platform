import { useQuery } from "@tanstack/react-query";
import { createContext, useContext } from "react";
import {
  type Agent,
  type AgentProgram,
  listAgentPrograms,
  listAgents,
  listProjects,
  listRepositories,
  listRoles,
  listTeams,
  type Organization,
  type Project,
  type Repository,
  type Role,
  type Team,
} from "./api/organization";
import { getSettings, listOutcomes, type Rules } from "./api/work";

/** Work goes on without the founder, so pages about work ask again this often, in milliseconds. */
export const refreshInterval = 2000;

/** What nearly every page needs to know about the organization it is in. */
export interface Workspace {
  organization: Organization;
  teams: Team[];
  projects: Project[];
  repositories: Repository[];
  roles: Role[];
  agents: Agent[];
  programs: AgentProgram[];
  rules: Rules;
  isPaused: boolean;
}

export const WorkspaceContext = createContext<Workspace | null>(null);

export function useWorkspace(): Workspace {
  const workspace = useContext(WorkspaceContext);
  if (!workspace) {
    throw new Error("This page is outside an organization.");
  }

  return workspace;
}

export function useLoadedWorkspace(organization: Organization) {
  return useQuery({
    queryKey: ["workspace", organization],
    queryFn: () => loadWorkspace(organization),
  });
}

async function loadWorkspace(organization: Organization): Promise<Workspace> {
  const { id } = organization;
  const [teams, projects, repositories, roles, agents, programs, settings] = await Promise.all([
    listTeams(id),
    listProjects(id),
    listRepositories(id),
    listRoles(id),
    listAgents(id),
    listAgentPrograms(),
    getSettings(id),
  ]);
  return { organization, teams, projects, repositories, roles, agents, programs, ...settings };
}

/** All outcomes of the organization, the newest first. */
export const useOutcomes = (organizationId: string) =>
  useQuery({
    queryKey: ["outcomes", organizationId],
    queryFn: () => listOutcomes(organizationId),
    refetchInterval: refreshInterval,
  });

export type AgentName = Pick<Agent, "id" | "name">;

export const findAgent = ({ agents }: Workspace, id: string): AgentName =>
  agents.find((agent) => agent.id === id) ?? { id, name: "An agent" };

/** The agent that plans the work of a project, or undefined while its team has none. */
export function findLead({ teams, agents }: Workspace, project: Project) {
  const leadId = teams.find(({ id }) => id === project.teamId)?.leadId;
  return agents.find(({ id }) => id === leadId);
}

export function listMembers({ roles, agents }: Workspace, teamId: string): Agent[] {
  const ids = roles.filter((role) => role.teamId === teamId).map(({ id }) => id);
  return agents.filter(({ roleId }) => ids.includes(roleId));
}

export const listRepositoriesOf = ({ repositories }: Workspace, projectId: string) =>
  repositories.filter((repository) => repository.projectId === projectId);
