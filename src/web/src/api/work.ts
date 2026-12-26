import { client, read, type Schemas, send } from "./client";

export type Outcome = Schemas["OutcomeResponse"];
export type Task = Schemas["TaskResponse"];
export type TaskState = Schemas["TaskState"];
export type Submission = Schemas["SubmissionResponse"];
export type HistoryEntry = Schemas["HistoryResponse"];
export type Session = Schemas["SessionResponse"];
export type Rules = Schemas["OutcomeRules"];
export type StoppedStep = Schemas["StoppedStepResponse"];
export type Decision = Partial<Schemas["DecideRequest"]> & Pick<Schemas["DecideRequest"], "kind">;

const root = "/api/organizations/{organizationId}";

/** Where an outcome is. */
export interface OutcomeAddress {
  organizationId: string;
  outcomeId: string;
}

export const listOutcomes = (organizationId: string) =>
  read(client.GET(`${root}/outcomes`, { params: { path: { organizationId } } }));

export const stateOutcome = (
  organizationId: string,
  id: string,
  body: Schemas["StateOutcomeRequest"],
) => send(client.PUT(`${root}/outcomes/{id}`, { params: { path: { organizationId, id } }, body }));

export const listTasks = (path: OutcomeAddress) =>
  read(client.GET(`${root}/outcomes/{outcomeId}/tasks`, { params: { path } }));

export const listSubmissions = (path: OutcomeAddress & { taskId: string }) =>
  read(client.GET(`${root}/outcomes/{outcomeId}/tasks/{taskId}/submissions`, { params: { path } }));

export const listHistory = (path: OutcomeAddress) =>
  read(client.GET(`${root}/outcomes/{outcomeId}/history`, { params: { path } }));

export const listSessions = (path: OutcomeAddress) =>
  read(client.GET(`${root}/outcomes/{outcomeId}/sessions`, { params: { path } }));

export const listConversation = (organizationId: string, projectId: string) =>
  read(
    client.GET(`${root}/projects/{projectId}/conversation`, {
      params: { path: { organizationId, projectId } },
    }),
  );

export const writeNote = (organizationId: string, projectId: string, id: string, text: string) =>
  send(
    client.PUT(`${root}/projects/{projectId}/notes/{id}`, {
      params: { path: { organizationId, projectId, id } },
      body: { text },
    }),
  );

export const answerQuestion = (path: OutcomeAddress & { id: string }, answer: string) =>
  send(
    client.PUT(`${root}/outcomes/{outcomeId}/questions/{id}/answer`, {
      params: { path },
      body: { answer },
    }),
  );

export const decide = (path: OutcomeAddress & { id: string }, decision: Decision) =>
  send(
    client.PUT(`${root}/outcomes/{outcomeId}/decisions/{id}`, {
      params: { path },
      body: { words: null, planNumber: null, commit: null, taskId: null, cap: null, ...decision },
    }),
  );

export const getSettings = (organizationId: string) =>
  read(client.GET(`${root}/settings`, { params: { path: { organizationId } } }));

export const setRules = (organizationId: string, rules: Rules) =>
  send(client.PUT(`${root}/rules`, { params: { path: { organizationId } }, body: { rules } }));

export const setPaused = (organizationId: string, isPaused: boolean) =>
  send(client.PUT(`${root}/pause`, { params: { path: { organizationId } }, body: { isPaused } }));

export const listStoppedSteps = (organizationId: string) =>
  read(client.GET(`${root}/stopped-steps`, { params: { path: { organizationId } } }));

export const restartStep = (organizationId: string, id: number) =>
  send(
    client.PUT(`${root}/stopped-steps/{id}/restart`, { params: { path: { organizationId, id } } }),
  );
