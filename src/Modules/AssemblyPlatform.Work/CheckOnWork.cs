using AssemblyPlatform.Data;
using AssemblyPlatform.Data.Queue;
using AssemblyPlatform.Work.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

/// <summary>Ends sessions that went quiet, and looks again at outcomes that something was missing for.</summary>
internal sealed class CheckOnWork(
    WorkDbContext database,
    DatabaseTransaction transaction,
    WorkQueue queue,
    IAgentSessions sessions) : IPeriodicCheck
{
    /// <summary>Long enough for a slow test suite, during which some agents report nothing.</summary>
    internal static readonly TimeSpan QuietAfter = TimeSpan.FromMinutes(15);

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var quietSince = DateTimeOffset.UtcNow - QuietAfter;
        var quiet = await database.Sessions
            .Where(session => session.State == SessionState.Active && session.LastActiveAt < quietSince)
            .Select(session => session.Id)
            .ToListAsync(cancellationToken);
        foreach (var sessionId in quiet)
        {
            // Spending only goes up, so the last report still counts.
            await sessions.EndAsync(sessionId, new SessionEnd(0, "The agent went quiet."), cancellationToken);
        }

        // Adding a lead, a reviewer or a permission happens in other modules, which do not know who waits.
        var heldUp = await database.Outcomes
            .Where(outcome => outcome.Obstacle != null)
            .Select(outcome => outcome.Id)
            .ToListAsync(cancellationToken);
        foreach (var outcomeId in heldUp)
        {
            await transaction.RunAsync(
                async () =>
                {
                    await queue.EnqueueAsync(AdvanceOutcome.StepKind, outcomeId, cancellationToken);
                    return true;
                },
                cancellationToken);
        }
    }
}
