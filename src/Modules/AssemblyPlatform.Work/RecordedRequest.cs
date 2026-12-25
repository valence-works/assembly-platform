namespace AssemblyPlatform.Work;

/// <summary>What an agent asked for and what Assembly answered. Rows are added and never changed.</summary>
internal sealed class RecordedRequest
{
    public const int MaximumDetailsLength = 300_000;

    public required Guid Id { get; init; }
    public required Guid OrganizationId { get; init; }
    public required Guid AgentId { get; init; }
    public required Guid OutcomeId { get; init; }
    public required ActionKind Action { get; init; }

    /// <summary>What was asked, as JSON. Also tells a repeat from another request that reuses the id.</summary>
    public required string Details { get; init; }

    public required string? Refusal { get; init; }
    public DateTimeOffset AnsweredAt { get; init; }
}
