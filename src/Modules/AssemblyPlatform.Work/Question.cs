namespace AssemblyPlatform.Work;

/// <summary>Something only the founder can tell an agent.</summary>
internal sealed class Question
{
    public const int MaximumTextLength = 4000;

    public required Guid Id { get; init; }
    public required Guid OutcomeId { get; init; }
    public required Guid AskedBy { get; init; }
    public required string Text { get; init; }
    public DateTimeOffset AskedAt { get; init; }
    public string? Answer { get; private set; }

    /// <summary>Returns false when it already has another answer.</summary>
    public bool TryAnswer(string answer)
    {
        Answer ??= answer;
        return Answer == answer;
    }
}
