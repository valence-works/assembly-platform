namespace AssemblyPlatform.Organizations.Contracts;

/// <summary>What other modules may ask about organizations.</summary>
public interface IOrganizationDirectory
{
    Task<bool> ExistsAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<bool> HasRoleAsync(Guid organizationId, Guid roleId, CancellationToken cancellationToken);

    /// <summary>Returns null when there is no such agent.</summary>
    Task<AgentRole?> FindAgentAsync(Guid agentId, CancellationToken cancellationToken);
}

/// <summary>Where an agent works and which role it fills.</summary>
public sealed record AgentRole(Guid OrganizationId, Guid RoleId);
