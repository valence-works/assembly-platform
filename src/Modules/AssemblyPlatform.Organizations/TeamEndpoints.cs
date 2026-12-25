using AssemblyPlatform.Data;
using AssemblyPlatform.Organizations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Organizations;

internal sealed record TeamResponse(Guid Id, string Name);

internal sealed record AddTeamRequest(string Name);

internal static class TeamEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var teams = endpoints.MapGroup("api/organizations/{organizationId:guid}/teams").WithTags("Organizations");
        teams.MapGet("", ListAsync).WithName("listTeams");
        teams.MapPut("{id:guid}", AddAsync).WithName("addTeam");
    }

    private static async Task<Ok<List<TeamResponse>>> ListAsync(
        Guid organizationId,
        [FromServices] OrganizationsDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await database.Teams
            .Where(team => team.OrganizationId == organizationId)
            .OrderBy(team => team.Name)
            .Select(team => new TeamResponse(team.Id, team.Name))
            .ToListAsync(cancellationToken));

    private static async Task<Results<Ok<TeamResponse>, NotFound, ValidationProblem, Conflict>> AddAsync(
        [AsParameters] MemberAddress address,
        AddTeamRequest request,
        [FromServices] IOrganizationDirectory organizations,
        [FromServices] AddOnce addOnce,
        CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (!TextColumn.Accepts(name, Team.MaximumNameLength))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["name"] = [$"Enter a team name of 1 to {Team.MaximumNameLength} characters."],
            });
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
            ? TypedResults.Ok(new TeamResponse(stored.Id, stored.Name))
            : TypedResults.Conflict();
    }
}
