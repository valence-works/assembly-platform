import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, test } from "vitest";
import type { HistoryEntry, Outcome } from "../api/work";
import {
  leadId,
  makeOutcome,
  openPage,
  organizationId,
  outcomeId,
  type Sent,
  taskId,
} from "../testing";

const page = `#/${organizationId}`;
const root = `/api/organizations/${organizationId}`;

const planEntry: HistoryEntry = {
  id: 1,
  outcomeId,
  taskId: null,
  kind: "PlanProposed",
  agentId: leadId,
  text: "Send it in parts",
  refused: null,
  happenedAt: "2026-12-26T10:00:00Z",
};

function answerWith(outcome: Outcome, entries: HistoryEntry[]) {
  return ({ path }: Sent) => {
    if (path.endsWith("/conversation")) {
      return Response.json(entries);
    }

    return path === `${root}/outcomes` ? Response.json([outcome]) : undefined;
  };
}

test("a message that got no answer is sent again with the same id", async () => {
  let isDown = true;
  const sent = openPage(page, ({ method }) =>
    method === "PUT" && isDown ? new Response(null, { status: 500 }) : undefined,
  );
  await userEvent.type(await screen.findByLabelText("Message to Ada"), "Export invoices");
  await userEvent.click(screen.getByRole("button", { name: "Start" }));
  await screen.findByRole("alert");

  isDown = false;
  await userEvent.click(screen.getByRole("button", { name: "Start" }));

  await waitFor(() => expect(sent).toHaveLength(2));
  expect(sent[1]).toEqual(sent[0]);
});

test("a thought starts nothing", async () => {
  const sent = openPage(page);
  await userEvent.type(await screen.findByLabelText("Message to Ada"), "By email instead?");
  await userEvent.click(screen.getByLabelText(/Just thinking aloud/));
  await userEvent.click(screen.getByRole("button", { name: "Keep this thought" }));

  await waitFor(() => expect(sent).toHaveLength(1));
  expect(sent[0]?.path).toContain("/notes/");
});

test("the founder approves the plan that is shown", async () => {
  const outcome = makeOutcome({ state: "PlanProposed", needsYou: "JudgePlan", planNumber: 2 });
  const sent = openPage(page, answerWith(outcome, [planEntry]));

  await userEvent.click(await screen.findByRole("button", { name: "Start this plan" }));

  await waitFor(() => expect(sent).toHaveLength(1));
  expect(sent[0]?.body).toMatchObject({ kind: "ApprovePlan", planNumber: 2 });
});

test("a plan asks approval only for the work that is left", async () => {
  const passed = { id: "p", title: "Lay the ground", state: "Passed", agentId: leadId } as const;
  const { tasks } = makeOutcome();
  const outcome = makeOutcome({ state: "PlanProposed", needsYou: "JudgePlan" });
  const details = { check: "", cap: 7, spent: 7, assignment: null };
  const next = { ...details, id: taskId, title: "Send it in parts", cap: 5 };
  openPage(page, (sent) =>
    sent.path.endsWith("/tasks")
      ? Response.json([{ ...details, id: "p", title: passed.title }, next])
      : answerWith({ ...outcome, tasks: [passed, ...tasks] }, [planEntry])(sent),
  );

  await screen.findByText(/caps add up to \$5\.00/);

  expect(screen.queryByText(passed.title)).toBeNull();
});

test("a plan that cannot be shown cannot be approved", async () => {
  const outcome = makeOutcome({ state: "PlanProposed", needsYou: "JudgePlan" });
  openPage(page, (sent) =>
    sent.path.endsWith("/tasks")
      ? new Response(null, { status: 500 })
      : answerWith(outcome, [planEntry])(sent),
  );

  const button = await screen.findByRole("button", { name: "Start this plan" });
  expect(button).toHaveProperty("disabled", true);
});

test("a question is answered where it was asked", async () => {
  const question = { id: "q1", agentId: leadId, text: "Which format?" };
  const outcome = makeOutcome({ needsYou: "AnswerQuestion", question });
  const entry: HistoryEntry = { ...planEntry, kind: "QuestionAsked", text: question.text };
  const sent = openPage(page, answerWith(outcome, [entry]));

  await userEvent.type(await screen.findByLabelText("Answer Ada"), "CSV");
  await userEvent.click(screen.getByRole("button", { name: "Answer" }));

  await waitFor(() => expect(sent).toHaveLength(1));
  expect(sent[0]).toMatchObject({
    path: `${root}/outcomes/${outcomeId}/questions/q1/answer`,
    body: { answer: "CSV" },
  });
});
