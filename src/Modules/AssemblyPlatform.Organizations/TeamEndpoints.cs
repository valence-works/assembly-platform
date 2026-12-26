using AssemblyPlatform.Data;
using AssemblyPlatform.Organizations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Organizations;

internal sealed record TeamResponse(Guid Id, string Name, Guid? LeadId);

internal sealed record AddTeamRequest(string Name);

internal sealed record PickLeadRequest(Guid AgentId);

internal static class TeamEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var teams = endpoints.MapGroup("api/organizations/{organizationId:guid}/teams").WithTags("Organizations");
        teams.MapGet("", ListAsync).WithName("listTeams");
        teams.MapPut("{id:guid}", AddAsync).WithName("addTeam");
        teams.MapPut("{id:guid}/name", RenameAsync).WithName("renameTeam");
        teams.MapPut("{id:guid}/lead", PickLeadAsync).WithName("pickLead");
    }

    private static async Task<Ok<List<TeamResponse>>> ListAsync(
        Guid organizationId,
        [FromServices] OrganizationsDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await database.Teams
            .Where(team => team.OrganizationId == organizationId)
            .OrderBy(team => team.Name)
            .Select(team => new TeamResponse(team.Id, team.Name, team.LeadId))
            .ToListAsync(cancellationToken));

    private static async Task<Results<Ok<TeamResponse>, NotFound, ValidationProblem, Conflict>> AddAsync(
        [AsParameters] MemberAddress address,
        AddTeamRequest request,
        [FromServices] IOrganizationDirectory organizations,
        [FromServices] AddOnce addOnce,
        CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var errors = Validate(name);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        if (!await organizations.ExistsAsync(address.OrganizationId, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        var stored = await addOnce.RunAsync(
            address.Id,
            new Team { Id = address.Id, OrganizationId = address.OrganizationId, Name = name },
            cancellationToken);

        return stored.OrganizationId == address.OrganizationId && stored.Name == name
            ? TypedResults.Ok(new TeamResponse(stored.Id, stored.Name, stored.LeadId))
            : TypedResults.Conflict();
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem>> RenameAsync(
        [AsParameters] MemberAddress address,
        AddTeamRequest request,
        [FromServices] OrganizationsDbContext database,
        CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var errors = Validate(name);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var changed = await database.Teams
            .Where(team => team.Id == address.Id && team.OrganizationId == address.OrganizationId)
            .ExecuteUpdateAsync(team => team.SetProperty(t => t.Name, name), cancellationToken);
        return changed == 1 ? TypedResults.NoContent() : TypedResults.NotFound();
    }

    private static Dictionary<string, string[]> Validate(string name) =>
        TextColumn.Accepts(name, Team.MaximumNameLength)
            ? []
            : new() { ["name"] = [$"Enter a team name of 1 to {Team.MaximumNameLength} characters."] };

    /// <summary>The lead comes from the team itself. An agent never moves to another team, so that stays true.</summary>
    private static async Task<Results<NoContent, NotFound>> PickLeadAsync(
        [AsParameters] MemberAddress address,
        PickLeadRequest request,
        [FromServices] OrganizationsDbContext database,
        CancellationToken cancellationToken)
    {
        var updated = await database.Teams
            .Where(team => team.Id == address.Id && team.OrganizationId == address.OrganizationId)
            .Where(team => database.Agents.Any(agent => agent.Id == request.AgentId
                && database.Roles.Any(role => role.Id == agent.RoleId && role.TeamId == team.Id)))
            .ExecuteUpdateAsync(
                update => update.SetProperty(team => team.LeadId, request.AgentId),
                cancellationToken);
        return updated == 1 ? TypedResults.NoContent() : TypedResults.NotFound();
    }
}
