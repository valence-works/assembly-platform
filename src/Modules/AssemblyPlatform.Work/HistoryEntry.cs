namespace AssemblyPlatform.Work;

/// <summary>Something that happened in a project, for the founder to read. Rows are added and never changed.</summary>
internal sealed class HistoryEntry
{
    public long Id { get; init; }
    public required Guid ProjectId { get; init; }

    /// <summary>Null for a note, which belongs to no outcome.</summary>
    public required Guid? OutcomeId { get; init; }

    /// <summary>The task it is about, which a later plan may have dropped.</summary>
    public required Guid? TaskId { get; init; }

    public required HistoryKind Kind { get; init; }

    /// <summary>The agent that did it. Null when it was the founder or Assembly itself.</summary>
    public required Guid? AgentId { get; init; }

    /// <summary>What the agent or founder wrote, or why Assembly refused.</summary>
    public required string? Text { get; init; }

    /// <summary>What an agent tried when Assembly refused.</summary>
    public required ActionKind? Refused { get; init; }

    public DateTimeOffset HappenedAt { get; init; }
}

/// <summary>Stored by name, so renaming one needs a migration.</summary>
internal enum HistoryKind
{
    NoteWritten,
    OutcomeStated,
    PlanProposed,
    PlanApproved,
    PlanChangeAsked,
    TaskOffered,
    TaskAccepted,
    VersionSubmitted,
    FindingReported,
    VersionApproved,
    QuestionAsked,
    QuestionAnswered,
    ResultReady,
    ResultAccepted,
    ChangesAsked,
    Rejected,
    ActionRefused,
    CapRaised,
    WorkTriedAgain,
    AgentReplaced,
    WaitEnded,
    PullRequestOpened,
    ResultMerged,
}
