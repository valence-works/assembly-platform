import createClient from "openapi-fetch";
import type { components, paths } from "./schema";

export type Organization = components["schemas"]["OrganizationResponse"];
export type Outcome = components["schemas"]["OutcomeResponse"];

const client = createClient<paths>({ baseUrl: window.location.origin });

export async function listOrganizations(): Promise<Organization[]> {
  return dataOrThrow(await client.GET("/api/organizations"));
}

export async function createOrganization(id: string, name: string): Promise<Organization> {
  const path = { id };
  return dataOrThrow(
    await client.PUT("/api/organizations/{id}", { params: { path }, body: { name } }),
  );
}

export async function listOutcomes(organizationId: string): Promise<Outcome[]> {
  const path = { organizationId };
  return dataOrThrow(
    await client.GET("/api/organizations/{organizationId}/outcomes", { params: { path } }),
  );
}

export async function stateOutcome(organizationId: string, id: string, statement: string) {
  const { response } = await client.PUT("/api/organizations/{organizationId}/outcomes/{id}", {
    params: { path: { organizationId, id } },
    body: { statement },
  });
  throwUnlessOk(response);
}

function dataOrThrow<T>(result: { data?: T; response: Response }): T {
  throwUnlessOk(result.response);
  return result.data as T;
}

function throwUnlessOk(response: Response) {
  if (!response.ok) {
    throw new Error(`Assembly answered with status ${response.status}.`);
  }
}
