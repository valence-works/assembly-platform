using AssemblyPlatform.Organizations.Contracts;
using AssemblyPlatform.Work.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

/// <summary>Decides what to do with a step that cannot simply start: the rules say who has to help.</summary>
internal sealed class StuckWork(
    WorkDbContext database,
    IOrganizationDirectory organizations,
    Interventions interventions)
{
    /// <summary>How often the same work is tried before somebody has to look at it.</summary>
    private const int MaximumAttempts = 2;

    /// <summary>However the rules are set, the founder hears about a task that keeps failing.</summary>
    private const int MaximumFailuresPerTask = 6;

    /// <summary>
    /// Returns the step to start, which may be one for the lead instead, or what the founder has to solve.
    /// </summary>
    public async Task<(NextStep? Step, Obstacle? Obstacle)> CheckAsync(
        Outcome outcome,
        NextStep step,
        List<Session> sessions,
        CancellationToken cancellationToken)
    {
        var task = await database.Tasks.SingleOrDefaultAsync(t => t.Id == step.TaskId, cancellationToken);
        if (SpentOn(step.TaskId, sessions) >= (task?.Cap ?? outcome.PlanningCap))
        {
            return await FindHigherCapAsync(outcome, task, sessions, cancellationToken);
        }

        if (HasRoomToTry(step, sessions))
        {
            return (step, null);
        }

        var failures = sessions.Count(session =>
            session.TaskId == step.TaskId && session.State == SessionState.Failed);
        if (outcome.Rules.StuckAgent == StuckAgent.LeadReplaces
            && step.Purpose == SessionPurpose.Build
            && failures < MaximumFailuresPerTask
            && await FindLeadAsync(outcome, sessions, cancellationToken) is { } lead)
        {
            await interventions.ReplaceAgentAsync(outcome, step.TaskId, cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            var round = await database.CountUnassignedAsync(outcome.Id, cancellationToken);
            return (new NextStep(lead, SessionPurpose.Assign, null, round), null);
        }

        return (null, new Obstacle(
            step.Purpose == SessionPurpose.Review ? ObstacleKind.ReviewerStuck : ObstacleKind.AgentStuck,
            step.TaskId,
            $"An agent stopped {MaximumAttempts} times without finishing its work."));
    }

    private async Task<(NextStep? Step, Obstacle? Obstacle)> FindHigherCapAsync(
        Outcome outcome,
        OutcomeTask? task,
        List<Session> sessions,
        CancellationToken cancellationToken)
    {
        if (task is not null
            && outcome.Rules.LeadMayRaiseCapTo > task.Cap
            && await FindLeadAsync(outcome, sessions, cancellationToken) is { } lead)
        {
            var step = new NextStep(lead, SessionPurpose.RaiseCap, null, task.Position);
            if (HasRoomToTry(step, sessions))
            {
                return (step, null);
            }
        }

        var text = task is null
            ? $"Planning reached its cap of {History.Money(outcome.PlanningCap)}."
            : $"\"{task.Title}\" reached its cap of {History.Money(task.Cap)}.";
        return (null, new Obstacle(ObstacleKind.CapReached, task?.Id, text));
    }

    /// <summary>Returns null when the lead cannot help, because it has nothing left to spend.</summary>
    private async Task<Guid?> FindLeadAsync(
        Outcome outcome,
        List<Session> sessions,
        CancellationToken cancellationToken) =>
        SpentOn(null, sessions) < outcome.PlanningCap
            ? await organizations.FindLeadAsync(outcome.ProjectId, cancellationToken)
            : null;

    private static decimal SpentOn(Guid? taskId, List<Session> sessions) =>
        sessions.Where(session => session.TaskId == taskId).Sum(session => session.Spent);

    private static bool HasRoomToTry(NextStep step, List<Session> sessions) =>
        sessions.Count(session => session is { State: SessionState.Failed, IsForgiven: false } && session.IsFor(step))
            < MaximumAttempts;
}
