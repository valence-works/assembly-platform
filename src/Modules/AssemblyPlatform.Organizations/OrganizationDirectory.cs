using AssemblyPlatform.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Organizations;

internal sealed class OrganizationDirectory(OrganizationsDbContext database) : IOrganizationDirectory
{
    public Task<bool> ExistsAsync(Guid organizationId, CancellationToken cancellationToken) =>
        database.Organizations.AnyAsync(organization => organization.Id == organizationId, cancellationToken);

    public Task<bool> HasRoleAsync(Guid organizationId, Guid roleId, CancellationToken cancellationToken) =>
        database.Roles.AnyAsync(
            role => role.Id == roleId && role.OrganizationId == organizationId,
            cancellationToken);

    public Task<AgentRole?> FindAgentAsync(Guid agentId, CancellationToken cancellationToken) =>
        database.Agents
            .Where(agent => agent.Id == agentId)
            .Select(agent => new AgentRole(agent.OrganizationId, agent.RoleId))
            .SingleOrDefaultAsync(cancellationToken);
}
