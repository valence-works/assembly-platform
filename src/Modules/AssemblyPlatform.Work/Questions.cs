using AssemblyPlatform.Data;
using AssemblyPlatform.Data.Queue;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal sealed class Questions(
    WorkDbContext database,
    DatabaseTransaction transaction,
    WorkQueue queue,
    History history)
{
    /// <summary>One question at a time, so the founder always knows what an answer is about.</summary>
    public async Task<string?> AskAsync(
        Outcome outcome,
        Guid agentId,
        string text,
        CancellationToken cancellationToken)
    {
        if (!TextColumn.Accepts(text, Question.MaximumTextLength))
        {
            return $"Ask your question in 1 to {Question.MaximumTextLength} characters.";
        }

        if (await database.Questions.AnyAsync(
                question => question.OutcomeId == outcome.Id && question.Answer == null,
                cancellationToken))
        {
            return "The founder has not answered the previous question yet.";
        }

        database.Add(new Question
        {
            Id = Guid.NewGuid(),
            OutcomeId = outcome.Id,
            AskedBy = agentId,
            Text = text,
        });
        return null;
    }

    /// <summary>Returns false when the question already has another answer.</summary>
    public Task<bool> AnswerAsync(Outcome outcome, Guid questionId, string answer, CancellationToken cancellationToken) =>
        transaction.RunExclusiveAsync(
            outcome.Id,
            async () =>
            {
                var question = await database.Questions.SingleAsync(q => q.Id == questionId, cancellationToken);
                var isNew = question.Answer is null;
                if (!question.TryAnswer(answer))
                {
                    return false;
                }

                if (isNew)
                {
                    history.AddWithoutAgent(outcome, HistoryKind.QuestionAnswered, answer);
                }

                await database.SaveChangesAsync(cancellationToken);
                await queue.EnqueueAsync(AdvanceOutcome.StepKind, outcome.Id, cancellationToken);
                return true;
            },
            cancellationToken);
}
