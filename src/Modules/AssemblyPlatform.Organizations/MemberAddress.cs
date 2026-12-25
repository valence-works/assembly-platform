namespace AssemblyPlatform.Organizations;

/// <summary>The path to a role or an agent inside an organization.</summary>
internal sealed record MemberAddress(Guid OrganizationId, Guid Id);
