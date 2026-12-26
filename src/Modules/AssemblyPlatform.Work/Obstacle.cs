namespace AssemblyPlatform.Work;

/// <summary>What keeps an outcome from moving, for the founder to solve.</summary>
/// <param name="Kind">Which kind of answer helps.</param>
/// <param name="TaskId">The task that is held up, or null when that is the outcome as a whole.</param>
/// <param name="Text">What the founder reads.</param>
internal sealed record Obstacle(ObstacleKind Kind, Guid? TaskId, string Text);

/// <summary>Stored by name, so renaming one needs a migration.</summary>
internal enum ObstacleKind
{
    NoRepository,
    NoLead,
    NoReviewer,
    CapReached,

    /// <summary>The outcome this one waits for was rejected.</summary>
    WaitsInVain,
    AgentStuck,

    /// <summary>Replacing the builder does not help here.</summary>
    ReviewerStuck,
}
