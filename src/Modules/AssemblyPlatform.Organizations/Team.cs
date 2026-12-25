namespace AssemblyPlatform.Organizations;

/// <summary>Roles and the agents that fill them. A team may work on several projects.</summary>
internal sealed class Team
{
    public const int MaximumNameLength = 200;

    public required Guid Id { get; init; }
    public required Guid OrganizationId { get; init; }
    public required string Name { get; init; }
}
