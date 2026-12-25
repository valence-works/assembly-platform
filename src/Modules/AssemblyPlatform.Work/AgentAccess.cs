using AssemblyPlatform.Authority.Contracts;
using AssemblyPlatform.Organizations.Contracts;

namespace AssemblyPlatform.Work;

/// <summary>Decides what an agent can see and do, from its team and its role.</summary>
internal sealed class AgentAccess(
    WorkDbContext database,
    IOrganizationDirectory organizations,
    IRolePermissions permissions)
{
    public Task<AgentRole?> FindAgentAsync(Guid agentId, CancellationToken cancellationToken) =>
        organizations.FindAgentAsync(agentId, cancellationToken);

    /// <summary>An outcome of another team is reported as missing, so its existence does not leak.</summary>
    public async Task<Outcome?> FindOutcomeAsync(AgentRole agent, Guid id, CancellationToken cancellationToken)
    {
        var outcome = await database.Outcomes.FindAsync([id], cancellationToken);
        return outcome is not null
            && await organizations.WorksOnAsync(agent.TeamId, outcome.ProjectId, cancellationToken)
            ? outcome
            : null;
    }

    /// <summary>Returns why the agent may not do this, or null when it may.</summary>
    public async Task<string?> RefuseAsync(
        Outcome outcome,
        AgentRole agent,
        Permission needed,
        CancellationToken cancellationToken)
    {
        if (!await permissions.AllowAsync(agent.RoleId, needed, cancellationToken))
        {
            return $"This role does not have the permission {needed}.";
        }

        return outcome.IsClosed ? "The founder has closed this outcome." : null;
    }
}
