namespace AssemblyPlatform.Work;

/// <summary>The rules an organization gives to every new outcome.</summary>
internal sealed class OrganizationRules
{
    public required Guid OrganizationId { get; init; }
    public required OutcomeRules Rules { get; set; }
}
