import { client, read, type Schemas, send } from "./client";

export type Organization = Schemas["OrganizationResponse"];
export type Team = Schemas["TeamResponse"];
export type Project = Schemas["ProjectResponse"];
export type Repository = Schemas["RepositoryResponse"];
export type Role = Schemas["RoleResponse"];
export type Agent = Schemas["AgentResponse"];
export type AgentProgram = Schemas["AgentProgramResponse"];
export type Permission = Schemas["Permission"];

const root = "/api/organizations/{organizationId}";

export const listOrganizations = () => read(client.GET("/api/organizations"));

export const listAgentPrograms = () => read(client.GET("/api/agent-programs"));

export const createOrganization = (id: string, name: string) =>
  send(client.PUT("/api/organizations/{id}", { params: { path: { id } }, body: { name } }));

export const listTeams = (organizationId: string) =>
  read(client.GET(`${root}/teams`, { params: { path: { organizationId } } }));

export const listProjects = (organizationId: string) =>
  read(client.GET(`${root}/projects`, { params: { path: { organizationId } } }));

export const listRepositories = (organizationId: string) =>
  read(client.GET(`${root}/repositories`, { params: { path: { organizationId } } }));

export const listRoles = (organizationId: string) =>
  read(client.GET(`${root}/roles`, { params: { path: { organizationId } } }));

export const listAgents = (organizationId: string) =>
  read(client.GET(`${root}/agents`, { params: { path: { organizationId } } }));

export const getPermissions = async (organizationId: string, roleId: string) =>
  (
    await read(
      client.GET(`${root}/roles/{roleId}/permissions`, {
        params: { path: { organizationId, roleId } },
      }),
    )
  ).permissions;

/** Where something of an organization is. */
export interface Address {
  organizationId: string;
  id: string;
}

export const addTeam = (path: Address, name: string) =>
  send(client.PUT(`${root}/teams/{id}`, { params: { path }, body: { name } }));

export const renameTeam = (path: Address, name: string) =>
  send(client.PUT(`${root}/teams/{id}/name`, { params: { path }, body: { name } }));

export const pickLead = (path: Address, agentId: string) =>
  send(client.PUT(`${root}/teams/{id}/lead`, { params: { path }, body: { agentId } }));

export const addProject = (path: Address, body: Schemas["AddProjectRequest"]) =>
  send(client.PUT(`${root}/projects/{id}`, { params: { path }, body }));

export const changeProject = (path: Address, body: Schemas["AddProjectRequest"]) =>
  send(client.PUT(`${root}/projects/{id}/details`, { params: { path }, body }));

export const addRepository = (path: Address, body: Schemas["AddRepositoryRequest"]) =>
  send(client.PUT(`${root}/repositories/{id}`, { params: { path }, body }));

export const moveRepository = (path: Address, url: string) =>
  send(client.PUT(`${root}/repositories/{id}/url`, { params: { path }, body: { url } }));

export const addRole = (path: Address, body: Schemas["AddRoleRequest"]) =>
  send(client.PUT(`${root}/roles/{id}`, { params: { path }, body }));

export const changeRole = (path: Address, body: Schemas["ChangeRoleRequest"]) =>
  send(client.PUT(`${root}/roles/{id}/details`, { params: { path }, body }));

export const setPermissions = (organizationId: string, roleId: string, permissions: Permission[]) =>
  send(
    client.PUT(`${root}/roles/{roleId}/permissions`, {
      params: { path: { organizationId, roleId } },
      body: { permissions },
    }),
  );

export const addAgent = (path: Address, body: Schemas["AddAgentRequest"]) =>
  send(client.PUT(`${root}/agents/{id}`, { params: { path }, body }));

export const pickProgram = (path: Address, program: string | null) =>
  send(client.PUT(`${root}/agents/{id}/program`, { params: { path }, body: { program } }));
