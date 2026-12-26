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
    public Task<bool> ReportAsync(Guid sessionId, SessionReport report, CancellationToken cancellationToken) =>
        ChangeAsync(
            sessionId,
            async (session, outcome) =>
            {
                session.Report(report.Spent, report.WasActive);
                if (!await HasReachedCapAsync(session, outcome, cancellationToken))
                {
                    return true;
                }

                // Not a failure: whether the work goes on depends on the cap, not on this agent.
                session.End(SessionState.Finished, "Reached the spending cap.");
                await queue.EnqueueAsync(AdvanceOutcome.StepKind, outcome.Id, cancellationToken);
                return false;
            },
            cancellationToken);

    public Task EndAsync(Guid sessionId, string? problem, CancellationToken cancellationToken) =>
        ChangeAsync(
            sessionId,
            async (session, outcome) =>
            {
                var next = await nextSteps.FindAsync(outcome, cancellationToken);
                var isLeftUndone = next.Steps.Any(session.IsFor)
                    && !await HasAskedAsync(session, cancellationToken);
                session.End(isLeftUndone ? SessionState.Failed : SessionState.Finished, Shorten(problem));
                await queue.EnqueueAsync(AdvanceOutcome.StepKind, outcome.Id, cancellationToken);
                return true;
            },
            cancellationToken);

    /// <summary>Returns false without changing anything when the session already ended.</summary>
    private async Task<bool> ChangeAsync(
        Guid sessionId,
        Func<Session, Outcome, Task<bool>> change,
        CancellationToken cancellationToken)
    {
        var outcomeId = await database.Sessions
            .Where(session => session.Id == sessionId)
            .Select(session => session.OutcomeId)
            .SingleAsync(cancellationToken);
        return await transaction.RunExclusiveAsync(
            outcomeId,
            async () =>
            {
                var session = await database.Sessions.SingleAsync(s => s.Id == sessionId, cancellationToken);
                if (session.State != SessionState.Active)
                {
                    return false;
                }

                var outcome = await database.Outcomes.SingleAsync(o => o.Id == outcomeId, cancellationToken);
                var result = await change(session, outcome);
                await database.SaveChangesAsync(cancellationToken);
                return result;
            },
            cancellationToken);
    }

    /// <summary>Every session about the same task counts, so replacing an agent does not give it a fresh cap.</summary>
    private async Task<bool> HasReachedCapAsync(
        Session session,
        Outcome outcome,
        CancellationToken cancellationToken)
    {
        var cap = session.TaskId is null
            ? outcome.PlanningCap
            : await database.Tasks
                .Where(task => task.Id == session.TaskId)
                .Select(task => task.Cap)
                .SingleAsync(cancellationToken);
        var others = await database.Sessions
            .Where(other => other.OutcomeId == outcome.Id && other.TaskId == session.TaskId && other.Id != session.Id)
            .SumAsync(other => other.Spent, cancellationToken);
        return others + session.Spent >= cap;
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
