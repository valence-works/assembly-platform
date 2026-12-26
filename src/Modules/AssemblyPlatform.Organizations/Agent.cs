namespace AssemblyPlatform.Organizations;

/// <summary>An agent that fills one role. Several agents may fill the same role.</summary>
internal sealed class Agent
{
    public const int MaximumNameLength = 200;

    public required Guid Id { get; init; }
    public required Guid OrganizationId { get; init; }
    public required Guid RoleId { get; init; }
    public required string Name { get; init; }

    /// <summary>What it runs on, by the name the server's configuration gives it. Null for the default.</summary>
    public string? Program { get; set; }
}
