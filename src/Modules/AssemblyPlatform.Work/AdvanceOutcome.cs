using AssemblyPlatform.Data.Queue;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

/// <summary>
/// Puts agents to work on whatever an outcome needs next. Runs after every change, and may run at any time:
/// it starts nothing twice. The queue holds the lock on the outcome while this runs.
/// </summary>
internal sealed class AdvanceOutcome(WorkDbContext database, NextSteps nextSteps) : IQueueHandler
{
    public const string StepKind = "work.advance-outcome";

    /// <summary>How often the same work is tried before the founder has to look at it.</summary>
    private const int MaximumAttempts = 2;

    public string Kind => StepKind;

    public async Task HandleAsync(Guid subjectId, CancellationToken cancellationToken)
    {
        var outcome = await database.Outcomes.SingleAsync(o => o.Id == subjectId, cancellationToken);
        outcome.HandToLead();
        var sessions = await database.Sessions
            .Where(session => session.OutcomeId == outcome.Id)
            .ToListAsync(cancellationToken);
        if (outcome.IsClosed)
        {
            sessions.FindAll(session => session.State == SessionState.Active)
                .ForEach(session => session.End(SessionState.Stopped));
        }

        var next = await nextSteps.FindAsync(outcome, cancellationToken);
        outcome.Obstacle = next.Obstacle;
        foreach (var step in next.Steps)
        {
            Start(step, outcome, sessions);
        }

        await database.SaveChangesAsync(cancellationToken);
    }

    private void Start(NextStep step, Outcome outcome, List<Session> sessions)
    {
        // An agent does one thing at a time to a task. When its session ends, this runs again.
        if (sessions.Exists(session => session.State == SessionState.Active
            && session.AgentId == step.AgentId
            && session.TaskId == step.TaskId))
        {
            return;
        }

        if (sessions.Count(session => session.State == SessionState.Failed && session.IsFor(step)) >= MaximumAttempts)
        {
            outcome.Obstacle ??= $"An agent stopped {MaximumAttempts} times without finishing its work.";
            return;
        }

        database.Add(new Session
        {
            Id = Guid.NewGuid(),
            OutcomeId = outcome.Id,
            AgentId = step.AgentId,
            Purpose = step.Purpose,
            TaskId = step.TaskId,
            Round = step.Round,
        });
    }
}
