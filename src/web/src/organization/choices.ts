import type { Rules } from "../api/work";

/** A rule with a few possible answers. */
export interface Choice {
  name: "startOfWork" | "stuckAgent" | "merging";
  title: string;
  help: string;
  options: { rule: Partial<Rules>; label: string; note: string }[];
}

export const choices: Choice[] = [
  {
    name: "startOfWork",
    title: "Starting work",
    help: "What happens when there is a plan.",
    options: [
      {
        rule: { startOfWork: "AfterApproval" },
        label: "After I approve the plan",
        note: "Nothing is spent on building until you’ve seen it.",
      },
      {
        rule: { startOfWork: "RightAway" },
        label: "Right after showing me the plan",
        note: "Faster. A wrong plan costs money before you notice.",
      },
    ],
  },
  {
    name: "stuckAgent",
    title: "When an agent stops",
    help: "Assembly first starts it again, with the work it has. This is for when that doesn’t help.",
    options: [
      {
        rule: { stuckAgent: "AskFounder" },
        label: "Ask me",
        note: "The task waits. Other work carries on.",
      },
      {
        rule: { stuckAgent: "LeadReplaces" },
        label: "The coordinator hands the task out again",
        note: "Whoever gets it goes on from the work that is there.",
      },
    ],
  },
  {
    name: "merging",
    title: "Merging",
    help: "What happens to a pull request that passed its review.",
    options: [
      {
        rule: { merging: "ByFounder" },
        label: "I merge it in GitHub",
        note: "You accept it here first.",
      },
      {
        rule: { merging: "OnAcceptance" },
        label: "Assembly merges when I accept",
        note: "One click instead of two.",
      },
      {
        rule: { merging: "AfterReview" },
        label: "Assembly merges once the review passes",
        note: "You don’t see it before it’s merged.",
      },
    ],
  },
];
