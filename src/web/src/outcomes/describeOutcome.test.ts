import { expect, test } from "vitest";
import { leadId, makeOutcome, taskId } from "../testing";
import { describeOutcome } from "./describeOutcome";

const context = { nameOf: () => "Bo", leadName: "Ada", isPaused: false };
const obstacle = { kind: "CapReached", taskId, text: "It reached its cap." } as const;
const delivery = {
  branch: "assembly/1",
  commit: "abc",
  pullRequestNumber: 7,
  pullRequestUrl: "https://github.com/harbor/portal/pull/7",
  state: "Open",
  problem: "A check still runs.",
  mayPass: true,
} as const;

test.each([
  [
    "a question",
    { needsYou: "AnswerQuestion", question: { id: "q", agentId: leadId, text: "Which?" } },
    "you",
    "Bo asks: Which?",
  ],
  ["an obstacle", { needsYou: "SolveObstacle", obstacle }, "you", "It reached its cap."],
  [
    "a delivery the founder has to solve",
    { needsYou: "SolveDelivery", delivery },
    "you",
    "A check still runs.",
  ],
  ["a problem that may pass", { state: "Accepted", delivery }, "running", "A check still runs."],
  [
    "a wait",
    { wait: { outcomeId: "o", reason: "Both change invoices." } },
    "next",
    "Both change invoices.",
  ],
  ["work", {}, "running", "Bo is working on: Send it in parts"],
  ["planning", { state: "Received", tasks: [] }, "running", "Ada is planning it."],
  ["a rejection", { state: "Rejected" }, "done", "You stopped this. Nothing was merged."],
] as const)("%s is told in one sentence", (_, changes, stage, now) => {
  const outcome = makeOutcome(changes as Parameters<typeof makeOutcome>[0]);

  expect(describeOutcome(outcome, context)).toMatchObject({ stage, now });
});

test("a pause stops work, but not what waits for the founder", () => {
  const paused = { ...context, isPaused: true };

  expect(describeOutcome(makeOutcome(), paused).label).toBe("Paused");
  expect(describeOutcome(makeOutcome({ needsYou: "JudgePlan" }), paused).label).toBe("Needs you");
});
