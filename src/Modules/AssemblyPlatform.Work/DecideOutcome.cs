using AssemblyPlatform.Data;
using AssemblyPlatform.Data.Queue;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal sealed class DecideOutcome(
    WorkDbContext database,
    DatabaseTransaction transaction,
    WorkQueue queue,
    Interventions interventions,
    History history)
{
    /// <summary>Returns why nothing changed, or null when the decision holds.</summary>
    public Task<string?> RunAsync(Decision decision, CancellationToken cancellationToken) =>
        transaction.RunExclusiveAsync(
            decision.Id,
            async () =>
            {
                // Agents change an outcome under the same lock, so the founder judges what is really there.
                await transaction.LockAsync(decision.OutcomeId, cancellationToken);
                var earlier = await database.Decisions.FindAsync([decision.Id], cancellationToken);
                if (earlier is not null)
                {
                    return earlier with { DecidedAt = decision.DecidedAt } == decision
                        ? null
                        : "This decision id was already used for something else.";
                }

                var outcome = await database.Outcomes.SingleAsync(o => o.Id == decision.OutcomeId, cancellationToken);
                var refusal = Outcome.IsAnswer(decision.Kind)
                    ? outcome.Decide(decision)
                    : await interventions.RunAsync(outcome, decision, cancellationToken);
                if (refusal is not null)
                {
                    return refusal;
                }

                if (decision.Kind is DecisionKind.ChangePlan or DecisionKind.AskForChanges)
                {
                    await interventions.ForgiveAsync(outcome, null, cancellationToken);
                }

                if (decision.Kind == DecisionKind.ChangePlan)
                {
                    await DropProposedTasksAsync(outcome.Id, cancellationToken);
                }

                database.Add(decision);
                history.AddDecision(outcome, decision);
                await database.SaveChangesAsync(cancellationToken);
                await queue.EnqueueAsync(AdvanceOutcome.StepKind, outcome.Id, cancellationToken);
                return null;
            },
            cancellationToken);

    /// <summary>
    /// Tasks of an earlier, approved plan all have an assignment, because the founder only sees a result once
    /// each of them passed. The lead's request keeps the text of the dropped ones.
    /// </summary>
    private async Task DropProposedTasksAsync(Guid outcomeId, CancellationToken cancellationToken) =>
        database.RemoveRange(await database.Tasks
            .Where(task => task.OutcomeId == outcomeId)
            .Where(task => !database.Assignments.Any(assignment => assignment.TaskId == task.Id))
            .ToListAsync(cancellationToken));
}
