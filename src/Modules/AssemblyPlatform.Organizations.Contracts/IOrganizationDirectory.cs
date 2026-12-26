namespace AssemblyPlatform.Organizations.Contracts;

/// <summary>What other modules may ask about organizations.</summary>
public interface IOrganizationDirectory
{
    Task<bool> ExistsAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<bool> HasTeamAsync(Guid organizationId, Guid teamId, CancellationToken cancellationToken);

    Task<bool> HasProjectAsync(Guid organizationId, Guid projectId, CancellationToken cancellationToken);

    /// <summary>Whether this team is the one that works on the project.</summary>
    Task<bool> WorksOnAsync(Guid teamId, Guid projectId, CancellationToken cancellationToken);

    Task<bool> HasRoleAsync(Guid organizationId, Guid roleId, CancellationToken cancellationToken);

    /// <summary>The agent that plans and hands out this project's work, or null when nobody was picked.</summary>
    Task<Guid?> FindLeadAsync(Guid projectId, CancellationToken cancellationToken);

    /// <summary>The agents of the team that works on this project, by name.</summary>
    Task<List<TeamAgent>> ListAgentsAsync(Guid projectId, CancellationToken cancellationToken);

    Task<List<ProjectRepository>> ListRepositoriesAsync(Guid projectId, CancellationToken cancellationToken);

    /// <summary>Returns null when there is no such agent.</summary>
    Task<AgentRole?> FindAgentAsync(Guid agentId, CancellationToken cancellationToken);
}

/// <summary>Source code that a project's outcomes may change.</summary>
public sealed record ProjectRepository(Guid Id, string Url);

/// <summary>One agent of a team.</summary>
public sealed record TeamAgent(Guid Id, string Name, Guid RoleId);

/// <summary>Where an agent works and which role it fills.</summary>
public sealed record AgentRole(Guid OrganizationId, Guid TeamId, Guid RoleId);
