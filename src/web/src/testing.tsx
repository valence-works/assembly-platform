import { QueryClientProvider } from "@tanstack/react-query";
import { cleanup, render } from "@testing-library/react";
import { afterEach, vi } from "vitest";
import type { Schemas } from "./api/client";
import { createQueryClient } from "./api/queryClient";
import { App } from "./App";

/** One request that the page sent. */
export interface Sent {
  method: string;
  path: string;
  body: unknown;
}

type Answer = (sent: Sent) => Response | undefined;

export const organizationId = "00000000-0000-4000-8000-000000000001";
export const outcomeId = "00000000-0000-4000-8000-000000000002";
export const leadId = "00000000-0000-4000-8000-000000000003";
export const taskId = "00000000-0000-4000-8000-000000000004";

/** What Assembly answers about an organization with a lead and nothing else to tell. */
const defaults: Record<string, unknown> = {
  "/api/organizations": [{ id: organizationId, name: "Harbor" }],
  "/api/agent-programs": [{ name: "Simulated", isContained: false }],
  "/teams": [{ id: organizationId, name: "Team", leadId }],
  "/projects": [{ id: organizationId, name: "Portal", teamId: organizationId }],
  "/repositories": [
    { id: "r", projectId: organizationId, url: "https://github.com/harbor/portal" },
  ],
  "/roles": [{ id: "lead", name: "Lead", instructions: "Plan.", teamId: organizationId }],
  "/agents": [{ id: leadId, name: "Ada", roleId: "lead", program: null }],
  [`/outcomes/${outcomeId}/tasks`]: [
    {
      id: taskId,
      title: "Send it in parts",
      check: "It is quick",
      cap: 5,
      spent: 0,
      assignment: null,
    },
  ],
  "/settings": {
    isPaused: false,
    rules: {
      startOfWork: "AfterApproval",
      spendingCap: 5,
      leadMayRaiseCapTo: null,
      stuckAgent: "AskFounder",
      merging: "ByFounder",
    },
  },
};

/** Opens a page with an Assembly that answers what the test says, and otherwise the defaults. */
export function openPage(page: string, answer: Answer = () => undefined): Sent[] {
  const sent: Sent[] = [];
  vi.stubGlobal("fetch", async (request: Request) => {
    const path = new URL(request.url).pathname;
    const isRead = request.method === "GET";
    const call = { method: request.method, path, body: isRead ? null : await request.json() };
    if (!isRead) {
      sent.push(call);
    }

    return answer(call) ?? answerDefault(call);
  });
  vi.stubGlobal(
    "ResizeObserver",
    class {
      observe = vi.fn();
      disconnect = vi.fn();
    },
  );
  window.location.hash = page;
  render(
    <QueryClientProvider client={createQueryClient()}>
      <App />
    </QueryClientProvider>,
  );
  return sent;
}

function answerDefault({ method, path }: Sent): Response {
  if (method !== "GET") {
    return new Response(null, { status: 204 });
  }

  const known =
    defaults[path] ?? defaults[path.replace(`/api/organizations/${organizationId}`, "")];
  return Response.json(known ?? []);
}

export function makeOutcome(changes: Partial<Schemas["OutcomeResponse"]> = {}) {
  return {
    id: outcomeId,
    projectId: organizationId,
    statement: "Customers can export invoices",
    state: "InProgress",
    needsYou: null,
    question: null,
    tasks: [{ id: taskId, title: "Send it in parts", state: "Building", agentId: leadId }],
    planNumber: 1,
    resultCommit: null,
    repositoryId: "r",
    wait: null,
    obstacle: null,
    isMergedByFounder: true,
    delivery: null,
    mergedAt: null,
    planningCap: 5,
    planningSpent: 0.1,
    spent: 1.5,
    statedAt: "2026-12-26T10:00:00Z",
    ...changes,
  } satisfies Schemas["OutcomeResponse"];
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});
