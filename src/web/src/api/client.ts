import createClient from "openapi-fetch";
import type { components, paths } from "./schema";

export type Schemas = components["schemas"];

export const client = createClient<paths>({
  baseUrl: window.location.origin,
  // Looked up at each call, so that a test can answer instead of Assembly.
  fetch: (request) => fetch(request),
});

/** The founder has to sign in, for the first time or again. */
export class SignedOutError extends Error {}

interface Result<T> {
  data?: T;
  error?: unknown;
  response: Response;
}

/** Returns what Assembly answered, or throws what it says is wrong. */
export async function read<T>(request: Promise<Result<T>>): Promise<T> {
  const result = await request;
  throwUnlessOk(result);
  return result.data as T;
}

/** For a change, which has no answer but may be refused. */
export async function send(request: Promise<Result<unknown>>): Promise<void> {
  throwUnlessOk(await request);
}

function throwUnlessOk({ response, error }: Result<unknown>) {
  if (response.status === 401) {
    throw new SignedOutError("Sign in again.");
  }

  if (!response.ok) {
    throw new Error(
      explain(error) ?? `Assembly answered with status ${String(response.status)}. Try again.`,
    );
  }
}

function explain(error: unknown): string | undefined {
  const problem = error as { errors?: Record<string, string[]>; refusal?: string } | undefined;
  const invalid = Object.values(problem?.errors ?? {})
    .flat()
    .join(" ");
  return problem?.refusal ?? (invalid || undefined);
}
