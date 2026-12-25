namespace AssemblyPlatform.Work;

/// <summary>A problem a reviewer found in one submission. The next submission has to deal with it.</summary>
internal sealed class Finding
{
    public const int MaximumTextLength = 20_000;

    public required Guid Id { get; init; }
    public required Guid SubmissionId { get; init; }
    public required Guid ReportedBy { get; init; }
    public required string Text { get; init; }
    public DateTimeOffset ReportedAt { get; init; }
}
