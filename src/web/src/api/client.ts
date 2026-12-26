import createClient from "openapi-fetch";
import type { components, paths } from "./schema";

export type Organization = components["schemas"]["OrganizationResponse"];
export type Outcome = components["schemas"]["OutcomeResponse"];

const client = createClient<paths>({
  baseUrl: window.location.origin,
  // Looked up at each call, so that a test can answer instead of Assembly.
  fetch: (request) => fetch(request),
});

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
  const result = await client.PUT("/api/organizations/{organizationId}/outcomes/{id}", {
    params: { path: { organizationId, id } },
    // Until there is a screen to pick a project, work goes to the first one, which shares this id.
    body: { projectId: organizationId, statement },
  });
  throwUnlessOk(result);
}

/** The founder has to sign in, for the first time or again. */
export class SignedOutError extends Error {}

interface Result<T> {
  data?: T;
  error?: unknown;
  response: Response;
}

function dataOrThrow<T>(result: Result<T>): T {
  throwUnlessOk(result);
  return result.data as T;
}

function throwUnlessOk({ response, error }: Result<unknown>) {
  if (response.status === 401) {
    throw new SignedOutError("Sign in again.");
  }

  if (!response.ok) {
    throw new Error(
      validationMessage(error) ?? `Assembly answered with status ${response.status}. Try again.`,
    );
  }
}

function validationMessage(error: unknown): string | undefined {
  const problem = error as { errors?: Record<string, string[]> } | undefined;
  return (
    Object.values(problem?.errors ?? {})
      .flat()
      .join(" ") || undefined
  );
}
