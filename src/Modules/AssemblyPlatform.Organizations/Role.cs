namespace AssemblyPlatform.Organizations;

/// <summary>A job in a team, such as lead, builder or reviewer. The founder defines them all.</summary>
internal sealed class Role
{
    public const int MaximumNameLength = 200;
    public const int MaximumInstructionsLength = 20_000;

    public required Guid Id { get; init; }
    public required Guid OrganizationId { get; init; }
    public required Guid TeamId { get; init; }
    public required string Name { get; init; }
    public required string Instructions { get; init; }
}
