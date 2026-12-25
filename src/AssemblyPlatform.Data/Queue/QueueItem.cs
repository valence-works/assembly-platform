namespace AssemblyPlatform.Data.Queue;

/// <summary>A step waiting to run. Its row is deleted in the same transaction as the step's changes.</summary>
public sealed class QueueItem
{
    public long Id { get; init; }
    public required string Kind { get; init; }
    public required Guid SubjectId { get; init; }
    public DateTimeOffset AvailableAt { get; init; }
    public int Attempts { get; init; }
    public string? LastError { get; init; }
}
