namespace AssemblyPlatform.Work;

/// <summary>
/// One agent at work on one thing. Everything a session needs comes from the record, so a new one can always
/// take over from an earlier one, with the same agent or another.
/// </summary>
internal sealed class Session
{
    public const int MaximumProblemLength = 4000;

    public required Guid Id { get; init; }
    public required Guid OutcomeId { get; init; }
    public required Guid AgentId { get; init; }
    public required SessionPurpose Purpose { get; init; }

    /// <summary>Null when the agent works on the outcome as a whole.</summary>
    public required Guid? TaskId { get; init; }

    /// <summary>Tells one piece of the same work from the next. Work that got nowhere stays in the same round.</summary>
    public required int Round { get; init; }

    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset? EndedAt { get; private set; }
    public SessionState State { get; private set; } = SessionState.Active;
    public string? Problem { get; private set; }

    /// <summary>In dollars.</summary>
    public decimal Spent { get; private set; }

    /// <summary>When the agent last did anything.</summary>
    public DateTimeOffset LastActiveAt { get; private set; } = DateTimeOffset.UtcNow;

    /// <summary>Set when the founder wants failed work tried again. A forgiven failure no longer counts.</summary>
    public bool IsForgiven { get; set; }

    /// <summary>Reports may arrive out of order, so spending never goes down.</summary>
    public void Report(decimal spent, bool wasActive)
    {
        Spent = Math.Max(Spent, spent);
        if (wasActive)
        {
            LastActiveAt = DateTimeOffset.UtcNow;
        }
    }

    public void End(SessionState state, string? problem = null)
    {
        if (State != SessionState.Active || state == SessionState.Active)
        {
            throw new InvalidOperationException($"A session that is {State} cannot become {state}.");
        }

        State = state;
        Problem = problem;
        EndedAt = DateTimeOffset.UtcNow;
    }

    public bool IsFor(NextStep step) =>
        AgentId == step.AgentId && Purpose == step.Purpose && TaskId == step.TaskId && Round == step.Round;
}

/// <summary>Stored by name, so renaming one needs a migration.</summary>
internal enum SessionPurpose
{
    Plan,
    Assign,
    Build,
    Review,
    RaiseCap,
}

/// <summary>Stored by name, so renaming one needs a migration.</summary>
internal enum SessionState
{
    Active,

    /// <summary>The agent did what the session was for, or somebody else has to act first.</summary>
    Finished,

    /// <summary>It ended and the work is still to be done.</summary>
    Failed,

    /// <summary>Assembly ended it, because the work was no longer wanted.</summary>
    Stopped,
}
