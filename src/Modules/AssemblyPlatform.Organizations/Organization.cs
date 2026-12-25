namespace AssemblyPlatform.Organizations;

internal sealed class Organization
{
    public const int MaximumNameLength = 200;

    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
