using AssemblyPlatform.Data;
using AssemblyPlatform.Organizations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Organizations;

internal sealed record ProjectResponse(Guid Id, string Name, Guid TeamId);

internal sealed record AddProjectRequest(string Name, Guid TeamId);

internal static class ProjectEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var projects = endpoints
            .MapGroup("api/organizations/{organizationId:guid}/projects")
            .WithTags("Organizations");
        projects.MapGet("", ListAsync).WithName("listProjects");
        projects.MapPut("{id:guid}", AddAsync).WithName("addProject");
    }

    private static async Task<Ok<List<ProjectResponse>>> ListAsync(
        Guid organizationId,
        [FromServices] OrganizationsDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await database.Projects
            .Where(project => project.OrganizationId == organizationId)
            .OrderBy(project => project.Name)
            .Select(project => new ProjectResponse(project.Id, project.Name, project.TeamId))
            .ToListAsync(cancellationToken));

    private static async Task<Results<Ok<ProjectResponse>, NotFound, ValidationProblem, Conflict>> AddAsync(
        [AsParameters] MemberAddress address,
        AddProjectRequest request,
        [FromServices] IOrganizationDirectory organizations,
        [FromServices] AddOnce addOnce,
        CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (!TextColumn.Accepts(name, Project.MaximumNameLength))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["name"] = [$"Enter a project name of 1 to {Project.MaximumNameLength} characters."],
            });
        }

        if (!await organizations.HasTeamAsync(address.OrganizationId, request.TeamId, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        var stored = await addOnce.RunAsync(
            address.Id,
            new Project
            {
                Id = address.Id,
                OrganizationId = address.OrganizationId,
                TeamId = request.TeamId,
                Name = name,
            },
            cancellationToken);

        return stored.OrganizationId == address.OrganizationId
            && stored.TeamId == request.TeamId
            && stored.Name == name
            ? TypedResults.Ok(new ProjectResponse(stored.Id, stored.Name, stored.TeamId))
            : TypedResults.Conflict();
    }
}
