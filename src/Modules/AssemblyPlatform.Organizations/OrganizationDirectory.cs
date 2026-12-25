using AssemblyPlatform.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Organizations;

internal sealed class OrganizationDirectory(OrganizationsDbContext database) : IOrganizationDirectory
{
    public Task<bool> ExistsAsync(Guid organizationId, CancellationToken cancellationToken) =>
        database.Organizations.AnyAsync(organization => organization.Id == organizationId, cancellationToken);

    public Task<bool> HasTeamAsync(Guid organizationId, Guid teamId, CancellationToken cancellationToken) =>
        database.Teams.AnyAsync(
            team => team.Id == teamId && team.OrganizationId == organizationId,
            cancellationToken);

    public Task<bool> HasProjectAsync(Guid organizationId, Guid projectId, CancellationToken cancellationToken) =>
        database.Projects.AnyAsync(
            project => project.Id == projectId && project.OrganizationId == organizationId,
            cancellationToken);

    public Task<bool> WorksOnAsync(Guid teamId, Guid projectId, CancellationToken cancellationToken) =>
        database.Projects.AnyAsync(
            project => project.Id == projectId && project.TeamId == teamId,
            cancellationToken);

    public Task<bool> HasRoleAsync(Guid organizationId, Guid roleId, CancellationToken cancellationToken) =>
        database.Roles.AnyAsync(
            role => role.Id == roleId && role.OrganizationId == organizationId,
            cancellationToken);

    public Task<AgentRole?> FindAgentAsync(Guid agentId, CancellationToken cancellationToken) =>
        (from agent in database.Agents
         join role in database.Roles on agent.RoleId equals role.Id
         where agent.Id == agentId
         select new AgentRole(agent.OrganizationId, role.TeamId, role.Id))
        .SingleOrDefaultAsync(cancellationToken);
}
