using AssemblyPlatform.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Organizations;

internal sealed record OrganizationResponse(Guid Id, string Name);

internal sealed record CreateOrganizationRequest(string Name);

internal static class OrganizationEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var organizations = endpoints.MapGroup("api/organizations").WithTags("Organizations");
        organizations.MapGet("", ListAsync).WithName("listOrganizations");
        organizations.MapPut("{id:guid}", CreateAsync).WithName("createOrganization");
    }

    private static async Task<Ok<List<OrganizationResponse>>> ListAsync(
        [FromServices] OrganizationsDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await database.Organizations
            .OrderBy(organization => organization.Name)
            .Select(organization => new OrganizationResponse(organization.Id, organization.Name))
            .ToListAsync(cancellationToken));

    /// <summary>The caller picks the id, so sending the same request twice creates one organization.</summary>
    private static async Task<Results<Ok<OrganizationResponse>, ValidationProblem, Conflict>> CreateAsync(
        Guid id,
        CreateOrganizationRequest request,
        [FromServices] AddOnce addOnce,
        CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (!TextColumn.Accepts(name, Organization.MaximumNameLength))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["name"] = [$"Enter a name of 1 to {Organization.MaximumNameLength} characters."],
            });
        }

        // Every organization can start work at once. Its first team and project reuse its id.
        var saved = await addOnce.RunAsync(
            id,
            new Organization { Id = id, Name = name },
            [
                new Team { Id = id, OrganizationId = id, Name = "Team" },
                new Project { Id = id, OrganizationId = id, TeamId = id, Name = name },
            ],
            cancellationToken);

        return saved.Name == name
            ? TypedResults.Ok(new OrganizationResponse(saved.Id, saved.Name))
            : TypedResults.Conflict();
    }
}
