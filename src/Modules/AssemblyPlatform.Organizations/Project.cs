namespace AssemblyPlatform.Organizations;

/// <summary>Where outcomes belong. One team works on all of them.</summary>
internal sealed class Project
{
    public const int MaximumNameLength = 200;

    public required Guid Id { get; init; }
    public required Guid OrganizationId { get; init; }
    public required Guid TeamId { get; init; }
    public required string Name { get; init; }
}
