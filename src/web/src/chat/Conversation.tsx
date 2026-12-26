import type { Project } from "../api/organization";
import type { HistoryEntry, Outcome } from "../api/work";
import { describeEvent } from "../outcomes/describeEvent";
import { hasCurrentResult } from "../outcomes/describeOutcome";
import { useDescribe, useOutcomeLink } from "../outcomes/useDescribe";
import { Status } from "../ui/parts";
import { keepAtEnd } from "./keepAtEnd";
import { PlanCard } from "./PlanCard";
import { QuestionCard } from "./QuestionCard";
import { Thought } from "./Thought";

interface Props {
  project: Project;
  entries: HistoryEntry[];
  outcomes: Outcome[];
}

export function Conversation({ project, entries, outcomes }: Props) {
  // Only the last message about an outcome shows how it stands, and what it asks of the founder.
  const last = new Map(entries.map(({ outcomeId, id }) => [outcomeId, id]));
  const stated = new Set(
    entries.flatMap(({ kind, text }) => (kind === "OutcomeStated" ? text : [])),
  );

  return (
    <div ref={keepAtEnd} className="messages" role="log" aria-label="Conversation">
      {entries.map((entry, index) => {
        if (entry.kind === "NoteWritten") {
          return (
            <Thought
              key={entry.id}
              entry={entry}
              project={project}
              isStarted={stated.has(entry.text)}
            />
          );
        }

        const outcome = outcomes.find(({ id }) => id === entry.outcomeId);
        return (
          <Message
            key={entry.id}
            entry={entry}
            outcome={outcome}
            isLast={last.get(entry.outcomeId) === entry.id}
            isNewSubject={index > 0 && entries[index - 1]?.outcomeId !== entry.outcomeId}
          />
        );
      })}
    </div>
  );
}

/** What the founder says in their own words. Everything else they do is a click. */
const spoken = new Set<HistoryEntry["kind"]>([
  "OutcomeStated",
  "PlanChangeAsked",
  "QuestionAnswered",
  "ChangesAsked",
  "Rejected",
]);

interface MessageProps {
  entry: HistoryEntry;
  outcome: Outcome | undefined;
  isLast: boolean;
  /** The message before it is about something else. */
  isNewSubject: boolean;
}

function Message({ entry, outcome, isLast, isNewSubject }: MessageProps) {
  // The card under a plan that waits for an answer says more about it.
  const hasCard = isLast && outcome?.needsYou === "JudgePlan";

  return (
    <>
      {isNewSubject && entry.kind !== "OutcomeStated" && (
        <p className="soft small clamp">About: {outcome?.statement}</p>
      )}
      {entry.text && spoken.has(entry.kind) ? (
        <div className="mine words">{entry.text}</div>
      ) : (
        <Theirs entry={entry} hasCard={hasCard} />
      )}
      {isLast && outcome && <Standing outcome={outcome} />}
    </>
  );
}

function Theirs({ entry, hasCard }: { entry: HistoryEntry; hasCard: boolean }) {
  const { nameOf } = useDescribe();
  const { kind, text } = entry;
  if (kind === "QuestionAsked") {
    return (
      <div className="theirs">
        <p className="words">{text}</p>
      </div>
    );
  }

  return (
    <div className="theirs">
      <p>
        {describeEvent(entry, nameOf)}
        {kind === "CapRaised" && ` to ${text ?? ""}`}.
      </p>
      {kind === "PlanProposed" && !hasCard && (
        <ol className="plan soft">
          {text?.split("\n").map((title, index) => (
            <li key={index}>{title}</li>
          ))}
        </ol>
      )}
    </div>
  );
}

/** How an outcome stands, under the last that was said about it. */
function Standing({ outcome }: { outcome: Outcome }) {
  const { describe } = useDescribe();
  const link = useOutcomeLink();
  const { tone, label, now } = describe(outcome);
  if (outcome.needsYou === "JudgePlan") {
    return <PlanCard outcome={outcome} />;
  }

  if (outcome.needsYou === "AnswerQuestion" && outcome.question) {
    return <QuestionCard outcome={outcome} question={outcome.question} />;
  }

  return (
    <div className="theirs">
      <div className="row wrap">
        <Status tone={tone}>{label}</Status>
        <span className="soft">{now}</span>
        <a href={link(outcome)}>{hasCurrentResult(outcome) ? "See the result" : "See the work"}</a>
      </div>
    </div>
  );
}
