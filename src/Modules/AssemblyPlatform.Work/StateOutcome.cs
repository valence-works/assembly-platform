using AssemblyPlatform.Data;
using AssemblyPlatform.Data.Queue;

namespace AssemblyPlatform.Work;

/// <summary>Records an outcome and queues its first step in one transaction.</summary>
internal sealed class StateOutcome(WorkDbContext database, DatabaseTransaction transaction, WorkQueue queue)
{
    /// <summary>Returns the outcome stored under this id, which on a repeat is the earlier one.</summary>
    public Task<Outcome> RunAsync(Outcome outcome, CancellationToken cancellationToken) =>
        transaction.RunExclusiveAsync(
            outcome.Id,
            async () =>
            {
                var existing = await database.Outcomes.FindAsync([outcome.Id], cancellationToken);
                if (existing is not null)
                {
                    return existing;
                }

                database.Add(outcome);
                await database.SaveChangesAsync(cancellationToken);
                await queue.EnqueueAsync(HandOutcomeToLead.StepKind, outcome.Id, cancellationToken);
                return outcome;
            },
            cancellationToken);
}
