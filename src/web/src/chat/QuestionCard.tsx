import { useRequest } from "../api/useRequest";
import { answerQuestion, type Outcome } from "../api/work";
import { useDescribe } from "../outcomes/useDescribe";
import { ErrorNote } from "../ui/parts";
import { useWorkspace } from "../workspace";
import { AnswerForm } from "./AnswerForm";

interface Props {
  outcome: Outcome;
  question: NonNullable<Outcome["question"]>;
}

export function QuestionCard({ outcome, question }: Props) {
  const { organization } = useWorkspace();
  const { nameOf } = useDescribe();
  // The question has the id here, because it takes one answer.
  const answer = useRequest((_, words: string) =>
    answerQuestion(
      { organizationId: organization.id, outcomeId: outcome.id, id: question.id },
      words,
    ),
  );

  return (
    <div className="theirs call">
      <AnswerForm
        label={`Answer ${nameOf(question.agentId)}`}
        button="Answer"
        isBusy={answer.isPending}
        onSend={(words) => answer.mutate(words)}
      />
      <ErrorNote error={answer.error} />
    </div>
  );
}
