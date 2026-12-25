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
        [FromServices] OrganizationsDbContext database,
        [FromServices] DatabaseTransaction transaction,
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

        var saved = await transaction.RunExclusiveAsync(
            id,
            async () =>
            {
                var existing = await database.Organizations.FindAsync([id], cancellationToken);
                if (existing is not null)
                {
                    return existing;
                }

                var created = new Organization { Id = id, Name = name };
                database.Add(created);
                await database.SaveChangesAsync(cancellationToken);
                return created;
            },
            cancellationToken);

        return saved.Name == name
            ? TypedResults.Ok(new OrganizationResponse(saved.Id, saved.Name))
            : TypedResults.Conflict();
    }
}
