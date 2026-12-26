import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, test } from "vitest";
import type { Outcome } from "../api/work";
import { makeOutcome, openPage, organizationId, outcomeId, taskId } from "../testing";

const root = `/api/organizations/${organizationId}/outcomes`;

function openOutcome(changes: Partial<Outcome>) {
  return openPage(`#/${organizationId}/${organizationId}/outcomes/${outcomeId}`, ({ path }) =>
    path === root ? Response.json([makeOutcome(changes)]) : undefined,
  );
}

test("the founder accepts the version that the page shows", async () => {
  const sent = openOutcome({ state: "Ready", needsYou: "JudgeResult", resultCommit: "abc1234" });

  await userEvent.click(await screen.findByRole("button", { name: "Accept" }));

  await waitFor(() => expect(sent).toHaveLength(1));
  expect(sent[0]?.body).toMatchObject({ kind: "Accept", commit: "abc1234" });
});

test("changes need words", async () => {
  const sent = openOutcome({ state: "Ready", needsYou: "JudgeResult", resultCommit: "abc1234" });
  await userEvent.click(await screen.findByRole("button", { name: "Ask for changes" }));
  const button = screen.getByRole("button", { name: "Send to Ada" });
  expect(button).toHaveProperty("disabled", true);

  await userEvent.type(screen.getByRole("textbox"), "Show progress");
  await userEvent.click(button);

  await waitFor(() => expect(sent).toHaveLength(1));
  expect(sent[0]?.body).toMatchObject({ kind: "AskForChanges", words: "Show progress" });
});

test("a cap is raised for the task that reached it", async () => {
  const obstacle = { kind: "CapReached", taskId, text: "It reached its cap of $5.00." } as const;
  const sent = openOutcome({ needsYou: "SolveObstacle", obstacle });

  await userEvent.click(await screen.findByRole("button", { name: "Raise the cap" }));

  await waitFor(() => expect(sent).toHaveLength(1));
  expect(sent[0]?.body).toMatchObject({ kind: "RaiseCap", taskId, cap: 10 });
});

test("the page says who merges, also before the pull request is there", async () => {
  const changes = { state: "Ready", needsYou: "JudgeResult", resultCommit: "abc1234" } as const;
  openOutcome({ ...changes, isMergedByFounder: false, delivery: null });

  await screen.findByRole("button", { name: "Accept and merge" });
});

test("a result that cannot be merged can still be sent back", async () => {
  const delivery = {
    branch: "assembly/1",
    commit: null,
    pullRequestNumber: null,
    pullRequestUrl: null,
    state: "Open" as const,
    problem: "It conflicts with main.",
    mayPass: false,
  };
  openOutcome({ state: "Ready", needsYou: "SolveDelivery", resultCommit: "abc1234", delivery });

  await screen.findByRole("button", { name: "Ask for changes" });
  expect(screen.getAllByText("It conflicts with main.").length).toBeGreaterThan(0);
});

test("a plan is approved on the page of its outcome too", async () => {
  const sent = openOutcome({ state: "PlanProposed", needsYou: "JudgePlan" });
  const button = await screen.findByRole("button", { name: "Start this plan" });
  await waitFor(() => expect(button).toHaveProperty("disabled", false));

  await userEvent.click(button);

  await waitFor(() => expect(sent).toHaveLength(1));
});

test("an outcome stops only after the founder confirmed it", async () => {
  const sent = openOutcome({});
  await userEvent.click(await screen.findByRole("button", { name: "Stop this outcome" }));
  expect(sent).toHaveLength(0);

  await userEvent.click(screen.getByRole("button", { name: "Stop for good" }));

  await waitFor(() => expect(sent).toHaveLength(1));
  expect(sent[0]?.body).toMatchObject({ kind: "Reject" });
});
