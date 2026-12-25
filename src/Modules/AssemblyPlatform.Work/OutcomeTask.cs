namespace AssemblyPlatform.Work;

/// <summary>One part of an outcome, with the check that tells whether it is done.</summary>
internal sealed class OutcomeTask
{
    public const int MaximumTitleLength = 300;
    public const int MaximumCheckLength = 2000;

    public required Guid Id { get; init; }
    public required Guid OutcomeId { get; init; }
    public required int Position { get; init; }
    public required string Title { get; init; }
    public required string Check { get; init; }
}
