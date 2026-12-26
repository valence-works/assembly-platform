import type { HistoryEntry } from "../api/work";

type Kind = HistoryEntry["kind"];

/** What the founder or Assembly did, in a sentence. Null when only an agent does this. */
const byNobodyElse: Record<Kind, string> = {
  NoteWritten: "You thought aloud",
  OutcomeStated: "You asked for this outcome",
  PlanApproved: "You approved the plan",
  PlanChangeAsked: "You asked for another plan",
  QuestionAnswered: "You answered",
  ResultReady: "Every task passed its review",
  ResultAccepted: "You accepted the result",
  ChangesAsked: "You asked for changes",
  Rejected: "You stopped this outcome",
  CapRaised: "You raised the cap",
  WorkTriedAgain: "You asked to try again",
  AgentReplaced: "You asked for another agent",
  WaitEnded: "You let this outcome start without waiting",
  PullRequestOpened: "Assembly opened a pull request",
  ResultMerged: "The result was merged",
  PlanProposed: "",
  TaskOffered: "",
  TaskAccepted: "",
  VersionSubmitted: "",
  FindingReported: "",
  VersionApproved: "",
  QuestionAsked: "",
  ActionRefused: "",
};

/** What an agent did, to put behind its name. */
const byAgent: Partial<Record<Kind, string>> = {
  PlanProposed: "made a plan",
  TaskOffered: "handed out the task",
  TaskAccepted: "accepted the task",
  VersionSubmitted: "submitted a version",
  FindingReported: "found a problem",
  VersionApproved: "approved the version",
  QuestionAsked: "asked you a question",
  CapRaised: "raised the cap",
};

const attempts: Record<NonNullable<HistoryEntry["refused"]>, string> = {
  Plan: "make a plan",
  Assign: "hand out the task",
  AcceptAssignment: "accept the task",
  Submit: "submit a version",
  ReportFinding: "report a problem",
  ApproveReview: "approve the version",
  AskFounder: "ask you a question",
  RaiseCap: "raise the cap",
};

export function describeEvent(
  { kind, agentId, refused }: HistoryEntry,
  nameOf: (agentId: string) => string,
): string {
  if (!agentId) {
    return byNobodyElse[kind];
  }

  const name = nameOf(agentId);
  return refused
    ? `Refused: ${name} tried to ${attempts[refused]}`
    : `${name} ${byAgent[kind] ?? "did something"}`;
}
