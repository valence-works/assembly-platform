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
    /// <summary>Counts what a session cost also when it ended before this report arrived.</summary>
    public Task<bool> ReportAsync(Guid sessionId, SessionReport report, CancellationToken cancellationToken) =>
        ChangeAsync(
            sessionId,
            async (session, outcome) =>
            {
                session.Report(report.Spent, report.WasActive);
                if (session.State != SessionState.Active)
                {
                    return false;
                }

                if (await database.IsPausedAsync(outcome.OrganizationId, cancellationToken))
                {
                    await EndAsync(session, SessionState.Stopped, null, cancellationToken);
                    return false;
                }

                if (!await HasReachedCapAsync(session, outcome, cancellationToken))
                {
                    return true;
                }

                // Not a failure: whether the work goes on depends on the cap, not on this agent.
                await EndAsync(session, SessionState.Finished, "Reached the spending cap.", cancellationToken);
                return false;
            },
            cancellationToken);

    public Task EndAsync(Guid sessionId, SessionEnd ending, CancellationToken cancellationToken) =>
        ChangeAsync(
            sessionId,
            async (session, outcome) =>
            {
                session.Report(ending.Spent, wasActive: false);
                if (session.State == SessionState.Active)
                {
                    await database.SaveChangesAsync(cancellationToken);
                    var state = await IsLeftUndoneAsync(session, outcome, cancellationToken)
                        ? SessionState.Failed
                        : SessionState.Finished;
                    await EndAsync(session, state, Shorten(ending.Problem), cancellationToken);
                }

                return true;
            },
            cancellationToken);

    private Task EndAsync(
        Session session,
        SessionState state,
        string? problem,
        CancellationToken cancellationToken)
    {
        session.End(state, problem);
        return queue.EnqueueAsync(AdvanceOutcome.StepKind, session.OutcomeId, cancellationToken);
    }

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
                var outcome = await database.Outcomes.SingleAsync(o => o.Id == outcomeId, cancellationToken);
                var result = await change(session, outcome);
                await database.SaveChangesAsync(cancellationToken);
                return result;
            },
            cancellationToken);
    }

    private async Task<bool> IsLeftUndoneAsync(
        Session session,
        Outcome outcome,
        CancellationToken cancellationToken)
    {
        if (await HasAskedAsync(session, cancellationToken))
        {
            return false;
        }

        if (session.Purpose == SessionPurpose.RaiseCap)
        {
            var task = await database.Tasks.SingleOrDefaultAsync(
                t => t.OutcomeId == outcome.Id && t.Position == session.Round, cancellationToken);
            return task is not null && await SumSpentAsync(outcome, task.Id, cancellationToken) >= task.Cap;
        }

        var next = await nextSteps.FindAsync(outcome, cancellationToken);
        return next.Steps.Any(session.IsFor);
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
        await database.SaveChangesAsync(cancellationToken);
        return await SumSpentAsync(outcome, session.TaskId, cancellationToken) >= cap;
    }

    private Task<decimal> SumSpentAsync(Outcome outcome, Guid? taskId, CancellationToken cancellationToken) =>
        database.Sessions
            .Where(session => session.OutcomeId == outcome.Id && session.TaskId == taskId)
            .SumAsync(session => session.Spent, cancellationToken);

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
