namespace AssemblyPlatform.Organizations;

/// <summary>The path to a team, project, role or agent inside an organization.</summary>
internal sealed record MemberAddress(Guid OrganizationId, Guid Id);
