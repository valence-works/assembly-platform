using AssemblyPlatform.Data;
using AssemblyPlatform.Organizations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Organizations;

internal sealed record RoleResponse(Guid Id, string Name, string Instructions);

internal sealed record AddRoleRequest(string Name, string Instructions);

internal static class RoleEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var roles = endpoints.MapGroup("api/organizations/{organizationId:guid}/roles").WithTags("Organizations");
        roles.MapGet("", ListAsync).WithName("listRoles");
        roles.MapPut("{id:guid}", AddAsync).WithName("addRole");
    }

    private static async Task<Ok<List<RoleResponse>>> ListAsync(
        Guid organizationId,
        [FromServices] OrganizationsDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await database.Roles
            .Where(role => role.OrganizationId == organizationId)
            .OrderBy(role => role.Name)
            .Select(role => new RoleResponse(role.Id, role.Name, role.Instructions))
            .ToListAsync(cancellationToken));

    private static async Task<Results<Ok<RoleResponse>, NotFound, ValidationProblem, Conflict>> AddAsync(
        [AsParameters] MemberAddress address,
        AddRoleRequest request,
        [FromServices] IOrganizationDirectory organizations,
        [FromServices] AddOnce addOnce,
        CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var instructions = request.Instructions.Trim();
        var errors = Validate(name, instructions);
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
            new Role
            {
                Id = address.Id,
                OrganizationId = address.OrganizationId,
                Name = name,
                Instructions = instructions,
            },
            cancellationToken);

        return stored.OrganizationId == address.OrganizationId
            && stored.Name == name
            && stored.Instructions == instructions
            ? TypedResults.Ok(new RoleResponse(stored.Id, stored.Name, stored.Instructions))
            : TypedResults.Conflict();
    }

    private static Dictionary<string, string[]> Validate(string name, string instructions)
    {
        var errors = new Dictionary<string, string[]>();
        if (!TextColumn.Accepts(name, Role.MaximumNameLength))
        {
            errors["name"] = [$"Enter a role name of 1 to {Role.MaximumNameLength} characters."];
        }

        if (!TextColumn.Accepts(instructions, Role.MaximumInstructionsLength))
        {
            errors["instructions"] = [$"Describe the role in 1 to {Role.MaximumInstructionsLength} characters."];
        }

        return errors;
    }
}
