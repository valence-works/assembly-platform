namespace AssemblyPlatform.Work;

/// <summary>What the founder decided about an outcome. Rows are added and never changed.</summary>
internal sealed record Decision
{
    public const int MaximumWordsLength = 4000;

    public required Guid Id { get; init; }
    public required Guid OutcomeId { get; init; }
    public required DecisionKind Kind { get; init; }

    /// <summary>What the founder wrote, which agents get unchanged.</summary>
    public required string? Words { get; init; }

    /// <summary>The plan the founder looked at. Only approving and changing a plan have one.</summary>
    public required int? PlanNumber { get; init; }

    /// <summary>The version the founder looked at. Only accepting and asking for changes have one.</summary>
    public required string? Commit { get; init; }

    /// <summary>The task it is about. Null when that is the outcome as a whole.</summary>
    public required Guid? TaskId { get; init; }

    /// <summary>The new spending cap, in dollars. Only raising a cap has one.</summary>
    public required decimal? Cap { get; init; }

    public DateTimeOffset DecidedAt { get; init; }
}

/// <summary>Stored by name, so renaming one needs a migration.</summary>
internal enum DecisionKind
{
    ApprovePlan,
    ChangePlan,
    Accept,
    AskForChanges,
    Reject,
    RaiseCap,
    TryAgain,
    ReplaceAgent,
    StopWaiting,
}
