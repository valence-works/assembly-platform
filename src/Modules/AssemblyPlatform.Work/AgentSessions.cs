using AssemblyPlatform.Data;
using AssemblyPlatform.Data.Queue;
using AssemblyPlatform.Work.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal sealed class AgentSessions(
    WorkDbContext database,
    DatabaseTransaction transaction,
    WorkQueue queue,
    NextSteps nextSteps) : IAgentSessions
{
    public async Task EndAsync(Guid sessionId, string? problem, CancellationToken cancellationToken)
    {
        var outcomeId = await database.Sessions
            .Where(session => session.Id == sessionId)
            .Select(session => session.OutcomeId)
            .SingleAsync(cancellationToken);
        await transaction.RunExclusiveAsync(
            outcomeId,
            async () =>
            {
                var session = await database.Sessions.SingleAsync(s => s.Id == sessionId, cancellationToken);
                if (session.State != SessionState.Active)
                {
                    return false;
                }

                var outcome = await database.Outcomes.SingleAsync(o => o.Id == outcomeId, cancellationToken);
                var next = await nextSteps.FindAsync(outcome, cancellationToken);
                var isLeftUndone = next.Steps.Any(session.IsFor)
                    && !await HasAskedAsync(session, cancellationToken);
                session.End(isLeftUndone ? SessionState.Failed : SessionState.Finished, Shorten(problem));
                await database.SaveChangesAsync(cancellationToken);
                await queue.EnqueueAsync(AdvanceOutcome.StepKind, outcomeId, cancellationToken);
                return true;
            },
            cancellationToken);
    }

    /// <summary>The founder may have answered before the agent stopped, and the next session gets the answer.</summary>
    private Task<bool> HasAskedAsync(Session session, CancellationToken cancellationToken) =>
        database.Questions.AnyAsync(
            question => question.OutcomeId == session.OutcomeId
                && question.AskedBy == session.AgentId
                && question.AskedAt >= session.StartedAt,
            cancellationToken);

    private static string? Shorten(string? problem) =>
        problem?.Length > Session.MaximumProblemLength ? problem[..Session.MaximumProblemLength] : problem;
}
