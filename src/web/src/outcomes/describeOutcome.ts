import type { Outcome, Task, TaskState } from "../api/work";
import type { Tone } from "../ui/parts";
import { formatMoment } from "../ui/format";

export type Stage = "next" | "running" | "you" | "done";

export interface Description {
  stage: Stage;
  tone: Tone;
  label: string;
  /** One sentence about what is happening now. */
  now: string;
}

export interface Context {
  nameOf: (agentId: string) => string;
  leadName: string;
  isPaused: boolean;
}

/** Whether there is a result to look at. Once changes are asked, the last one no longer counts. */
export const hasCurrentResult = ({ resultCommit, state }: Outcome) =>
  resultCommit !== null && (state === "Ready" || state === "Accepted" || state === "Rejected");

/** Puts into words what Assembly says about an outcome. */
export function describeOutcome(outcome: Outcome, context: Context): Description {
  if (outcome.needsYou) {
    const now = describeCall(outcome, outcome.needsYou, context);
    return { stage: "you", tone: "you", label: "Needs you", now };
  }

  return describeEnd(outcome) ?? describeWork(outcome, context);
}

function describeCall(
  { question, obstacle, delivery }: Outcome,
  call: NonNullable<Outcome["needsYou"]>,
  { nameOf }: Context,
): string {
  switch (call) {
    case "AnswerQuestion":
      return question ? `${nameOf(question.agentId)} asks: ${question.text}` : "";
    case "JudgePlan":
      return "The plan is waiting for your approval.";
    case "JudgeResult":
      return "Every check passed its review. Is it what you wanted?";
    case "SolveObstacle":
      return obstacle?.text ?? "";
    case "MergeResult":
      return "It passed its review and is yours to merge.";
    case "SolveDelivery":
      return delivery?.problem ?? "";
  }
}

function describeEnd({ state, mergedAt }: Outcome): Description | undefined {
  if (mergedAt) {
    const now = `Merged ${formatMoment(mergedAt)}.`;
    return { stage: "done", tone: "good", label: "Merged", now };
  }

  return state === "Rejected"
    ? {
        stage: "done",
        tone: "idle",
        label: "Rejected",
        now: "You stopped this. Nothing was merged.",
      }
    : undefined;
}

function describeWork(outcome: Outcome, context: Context): Description {
  if (context.isPaused) {
    return { stage: "running", tone: "idle", label: "Paused", now: "Paused by you." };
  }

  // An outcome can only wait once its plan says for what, and a new plan may say something else.
  if (outcome.wait && outcome.state === "InProgress") {
    return { stage: "next", tone: "idle", label: "Waiting", now: outcome.wait.reason };
  }

  const now = describeProgress(outcome, context);
  return { stage: "running", tone: "running", label: "Running", now };
}

function describeProgress(outcome: Outcome, { nameOf, leadName }: Context): string {
  switch (outcome.state) {
    case "Received":
    case "WaitingForPlan":
    case "PlanProposed":
      return `${leadName} is planning it.`;
    case "Ready":
    case "Accepted":
      return (
        outcome.delivery?.problem ??
        "It passed its review. Assembly is bringing it to the repository."
      );
    default: {
      const task = outcome.tasks.find(({ state }) => state !== "Passed");
      return task ? describeTask(task, nameOf) : `${leadName} is looking at what comes next.`;
    }
  }
}

export function describeTask(
  { title, state, agentId }: Outcome["tasks"][number],
  nameOf: Context["nameOf"],
): string {
  const name = agentId ? nameOf(agentId) : "Nobody";
  switch (state) {
    case "Waiting":
      return `Next: ${title}`;
    case "Building":
      return `${name} is working on: ${title}`;
    case "InReview":
      return `Being reviewed: ${title}`;
    case "BeingFixed":
      return `${name} is fixing what the review found in: ${title}`;
    case "Passed":
      return `Passed: ${title}`;
    case "Stopped":
      return `Stopped: ${title}`;
  }
}

export const taskStates: Record<TaskState, { label: string; tone: Tone }> = {
  Waiting: { label: "Not started", tone: "idle" },
  Building: { label: "Building", tone: "running" },
  InReview: { label: "In review", tone: "running" },
  BeingFixed: { label: "Being fixed", tone: "running" },
  Passed: { label: "Passed", tone: "good" },
  Stopped: { label: "Stopped", tone: "idle" },
};

export const sumCaps = (tasks: Task[]) => tasks.reduce((sum, { cap }) => sum + cap, 0);
