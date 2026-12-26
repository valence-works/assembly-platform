using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

/// <summary>What the founder can do to work that is under way.</summary>
/// <remarks>Each method returns why it refuses, or null when it is done.</remarks>
internal sealed class Interventions(WorkDbContext database)
{
    public async Task<string?> RunAsync(Outcome outcome, Decision decision, CancellationToken cancellationToken)
    {
        if (outcome.IsClosed)
        {
            return "This outcome is already closed.";
        }

        return decision.Kind switch
        {
            DecisionKind.RaiseCap => await RaiseCapAsync(outcome, decision.TaskId, decision.Cap, cancellationToken),
            DecisionKind.TryAgain => await TryAgainAsync(outcome, cancellationToken),
            DecisionKind.StopWaiting => StopWaiting(outcome),
            DecisionKind.ReplaceAgent => await ReplaceAgentAsync(outcome, decision.TaskId, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(decision), decision.Kind, null),
        };
    }

    /// <param name="outcome">The outcome.</param>
    /// <param name="taskId">The task, or null for planning.</param>
    /// <param name="cap">The new cap.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<string?> RaiseCapAsync(
        Outcome outcome,
        Guid? taskId,
        decimal? cap,
        CancellationToken cancellationToken)
    {
        var task = await FindTaskAsync(outcome, taskId, cancellationToken);
        if (taskId is not null && task is null)
        {
            return "There is no such task.";
        }

        if (cap is not { } amount || amount <= (task?.Cap ?? outcome.PlanningCap) || amount > OutcomeRules.MaximumCap)
        {
            return $"The new cap must be higher than the current one and at most {OutcomeRules.MaximumCap}.";
        }

        if (task is null)
        {
            outcome.PlanningCap = amount;
        }
        else
        {
            task.Cap = amount;
        }

        return null;
    }

    /// <summary>
    /// Takes a task away from its agent, whatever that agent is doing. Its submitted versions and its
    /// workspace stay, so the next agent goes on from there.
    /// </summary>
    public async Task<string?> ReplaceAgentAsync(
        Outcome outcome,
        Guid? taskId,
        CancellationToken cancellationToken)
    {
        var task = await FindTaskAsync(outcome, taskId, cancellationToken);
        var assignment = task is null
            ? null
            : await database.Assignments.SingleOrDefaultAsync(
                a => a.TaskId == task.Id && a.State != AssignmentState.Withdrawn, cancellationToken);
        if (assignment is null)
        {
            return "No agent has this task.";
        }

        assignment.Withdraw();
        var working = await database.Sessions
            .Where(session => session.TaskId == taskId && session.AgentId == assignment.AgentId)
            .Where(session => session.State == SessionState.Active)
            .ToListAsync(cancellationToken);
        working.ForEach(session => session.End(SessionState.Stopped, "Another agent takes over."));
        await ForgiveAsync(outcome, taskId, cancellationToken);
        return null;
    }

    private async Task<string?> TryAgainAsync(Outcome outcome, CancellationToken cancellationToken)
    {
        await ForgiveAsync(outcome, null, cancellationToken);
        return null;
    }

    /// <summary>Forgets earlier failures, of one task or of all, so the work gets its full number of tries again.</summary>
    public async Task ForgiveAsync(Outcome outcome, Guid? taskId, CancellationToken cancellationToken)
    {
        var failed = await database.Sessions
            .Where(session => session.OutcomeId == outcome.Id && session.State == SessionState.Failed)
            .Where(session => taskId == null || session.TaskId == taskId)
            .ToListAsync(cancellationToken);
        failed.ForEach(session => session.IsForgiven = true);
    }

    private static string? StopWaiting(Outcome outcome)
    {
        if (outcome.Wait is null)
        {
            return "This outcome is not waiting for another one.";
        }

        outcome.StopWaiting();
        return null;
    }

    private Task<OutcomeTask?> FindTaskAsync(Outcome outcome, Guid? taskId, CancellationToken cancellationToken) =>
        database.Tasks.SingleOrDefaultAsync(
            task => task.Id == taskId && task.OutcomeId == outcome.Id, cancellationToken);
}
