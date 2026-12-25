namespace AssemblyPlatform.Work;

/// <summary>Something the founder only wanted to say. It starts no work.</summary>
internal sealed record Note
{
    public const int MaximumTextLength = 4000;

    public required Guid Id { get; init; }
    public required Guid ProjectId { get; init; }
    public required string Text { get; init; }
}
