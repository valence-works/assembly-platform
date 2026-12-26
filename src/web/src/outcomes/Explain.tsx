import { useState } from "react";
import type { Decision, Outcome } from "../api/work";
import { ErrorNote } from "../ui/parts";
import { useDecide } from "./useDecide";
import { useDescribe } from "./useDescribe";

interface Props {
  outcome: Outcome;
  answer: "change" | "reject";
  onBack: () => void;
}

/** Asks the founder for the words that go with an answer that says no. */
export function Explain({ outcome, answer, onBack }: Props) {
  const [words, setWords] = useState("");
  const decide = useDecide(outcome);
  const { leadOf } = useDescribe();
  const leadName = leadOf(outcome.projectId)?.name ?? "the lead";
  const isChange = answer === "change";
  const decision: Decision = isChange
    ? { kind: "AskForChanges", commit: outcome.resultCommit, words }
    : { kind: "Reject", words: words || null };

  return (
    <>
      <h2>{isChange ? "What should change?" : "Stop this outcome?"}</h2>
      {!isChange && <p>Work on it stops for good, and nothing is merged. The history is kept.</p>}
      <label className="stack">
        <span className="soft small">
          {isChange ? `${leadName} gets your words as you write them.` : "Why? Optional."}
        </span>
        <textarea
          className="field"
          rows={5}
          value={words}
          onChange={(event) => setWords(event.target.value)}
        />
      </label>
      <button
        className={isChange ? "button primary" : "button danger"}
        disabled={decide.isPending || (isChange && !words.trim())}
        onClick={() => decide.mutate(decision)}
      >
        {isChange ? `Send to ${leadName}` : "Stop for good"}
      </button>
      <button className="button" onClick={onBack}>
        Back
      </button>
      <ErrorNote error={decide.error} />
    </>
  );
}
