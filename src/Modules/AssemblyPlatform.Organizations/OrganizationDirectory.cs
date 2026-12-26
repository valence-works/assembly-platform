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

    public Task<Guid?> FindLeadAsync(Guid projectId, CancellationToken cancellationToken) =>
        (from project in database.Projects
         join team in database.Teams on project.TeamId equals team.Id
         where project.Id == projectId
         select team.LeadId)
        .SingleOrDefaultAsync(cancellationToken);

    public Task<List<TeamAgent>> ListAgentsAsync(Guid projectId, CancellationToken cancellationToken) =>
        (from project in database.Projects
         join role in database.Roles on project.TeamId equals role.TeamId
         join agent in database.Agents on role.Id equals agent.RoleId
         where project.Id == projectId
         orderby agent.Name, agent.Id
         select new TeamAgent(agent.Id, agent.Name, role.Id, role.Name))
        .ToListAsync(cancellationToken);

    public Task<List<ProjectRepository>> ListRepositoriesAsync(
        Guid projectId,
        CancellationToken cancellationToken) =>
        database.Repositories
            .Where(repository => repository.ProjectId == projectId)
            .OrderBy(repository => repository.Url)
            .Select(repository => new ProjectRepository(repository.Id, repository.Url))
            .ToListAsync(cancellationToken);

    public Task<AgentProfile?> FindProfileAsync(Guid agentId, CancellationToken cancellationToken) =>
        (from agent in database.Agents
         join role in database.Roles on agent.RoleId equals role.Id
         where agent.Id == agentId
         select new AgentProfile(agent.Name, role.Name, role.Instructions, agent.Program))
        .SingleOrDefaultAsync(cancellationToken);

    public Task<AgentRole?> FindAgentAsync(Guid agentId, CancellationToken cancellationToken) =>
        (from agent in database.Agents
         join role in database.Roles on agent.RoleId equals role.Id
         where agent.Id == agentId
         select new AgentRole(agent.OrganizationId, role.TeamId, role.Id))
        .SingleOrDefaultAsync(cancellationToken);
}
