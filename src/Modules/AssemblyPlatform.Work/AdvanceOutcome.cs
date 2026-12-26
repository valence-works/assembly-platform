using AssemblyPlatform.Data.Queue;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

/// <summary>
/// Puts agents to work on whatever an outcome needs next. Runs after every change, and may run at any time:
/// it starts nothing twice. The queue holds the lock on the outcome while this runs.
/// </summary>
internal sealed class AdvanceOutcome(
    WorkDbContext database,
    NextSteps nextSteps,
    StuckWork stuckWork,
    WorkQueue queue) : IQueueHandler
{
    public const string StepKind = "work.advance-outcome";

    public string Kind => StepKind;

    public async Task HandleAsync(Guid subjectId, CancellationToken cancellationToken)
    {
        var outcome = await database.Outcomes.SingleAsync(o => o.Id == subjectId, cancellationToken);
        var sessions = await database.Sessions
            .Where(session => session.OutcomeId == outcome.Id)
            .ToListAsync(cancellationToken);
        outcome.HandToLead();
        outcome.Obstacle = null;
        if (outcome.IsClosed || await database.IsPausedAsync(outcome.OrganizationId, cancellationToken))
        {
            sessions.FindAll(session => session.State == SessionState.Active)
                .ForEach(session => session.End(SessionState.Stopped));
        }
        else
        {
            await StartAsync(outcome, sessions, cancellationToken);
        }

        await database.SaveChangesAsync(cancellationToken);
        if (outcome.IsClosed)
        {
            await WakeWaitingAsync(outcome, cancellationToken);
        }
    }

    private async Task WakeWaitingAsync(Outcome outcome, CancellationToken cancellationToken)
    {
        var waiting = await database.Outcomes
            .Where(other => other.Wait!.OutcomeId == outcome.Id && other.State == OutcomeState.InProgress)
            .OrderBy(other => other.Id)
            .Select(other => other.Id)
            .ToListAsync(cancellationToken);
        foreach (var outcomeId in waiting)
        {
            await queue.EnqueueAsync(StepKind, outcomeId, cancellationToken);
        }
    }

    private async Task StartAsync(Outcome outcome, List<Session> sessions, CancellationToken cancellationToken)
    {
        var next = await nextSteps.FindAsync(outcome, cancellationToken);
        outcome.Obstacle = next.Obstacle;
        foreach (var planned in next.Steps)
        {
            var answer = await stuckWork.CheckAsync(outcome, planned, sessions, cancellationToken);
            outcome.Obstacle ??= answer.Obstacle;

            // The same work never runs twice, also when another agent would be picked for it by now, and an
            // agent does one thing at a time to a task. When the active session ends, this runs again.
            if (answer.Step is { } step && !sessions.Exists(session => session.State == SessionState.Active
                && session.TaskId == step.TaskId
                && (session.Purpose == step.Purpose || session.AgentId == step.AgentId)))
            {
                var session = new Session
                {
                    Id = Guid.NewGuid(),
                    OutcomeId = outcome.Id,
                    AgentId = step.AgentId,
                    Purpose = step.Purpose,
                    TaskId = step.TaskId,
                    Round = step.Round,
                };
                sessions.Add(session);
                database.Add(session);
            }
        }
    }
}
