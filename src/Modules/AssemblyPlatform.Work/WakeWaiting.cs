using AssemblyPlatform.Data.Queue;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

/// <summary>
/// Looks again at every outcome that waited for one that just closed. This is a step of its own because a
/// step that advances one outcome must not touch the queue items of others: pausing does so too, and the two
/// could wait for each other. Both go by outcome id.
/// </summary>
internal sealed class WakeWaiting(WorkDbContext database, WorkQueue queue) : IQueueHandler
{
    public const string StepKind = "work.wake-waiting";

    public string Kind => StepKind;

    public async Task HandleAsync(Guid subjectId, CancellationToken cancellationToken)
    {
        var waiting = await database.Outcomes
            .Where(outcome => outcome.Wait!.OutcomeId == subjectId && outcome.State == OutcomeState.InProgress)
            .OrderBy(outcome => outcome.Id)
            .Select(outcome => outcome.Id)
            .ToListAsync(cancellationToken);
        foreach (var outcomeId in waiting)
        {
            await queue.EnqueueAsync(AdvanceOutcome.StepKind, outcomeId, cancellationToken);
        }
    }
}
