namespace AssemblyPlatform.Work;

/// <summary>What the founder chose for all work of one organization.</summary>
internal sealed class OrganizationSettings
{
    public required Guid OrganizationId { get; init; }

    /// <summary>The rules every new outcome gets.</summary>
    public OutcomeRules Rules { get; set; } = new();

    /// <summary>While this is set, no agent works.</summary>
    public bool IsPaused { get; set; }
}
