using AssemblyPlatform.Data;
using AssemblyPlatform.Organizations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Organizations;

internal sealed record RoleResponse(Guid Id, string Name, string Instructions, Guid TeamId);

internal sealed record AddRoleRequest(string Name, string Instructions, Guid TeamId);

internal sealed record ChangeRoleRequest(string Name, string Instructions);

internal static class RoleEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var roles = endpoints.MapGroup("api/organizations/{organizationId:guid}/roles").WithTags("Organizations");
        roles.MapGet("", ListAsync).WithName("listRoles");
        roles.MapPut("{id:guid}", AddAsync).WithName("addRole");
        roles.MapPut("{id:guid}/details", ChangeAsync).WithName("changeRole");
    }

    private static async Task<Ok<List<RoleResponse>>> ListAsync(
        Guid organizationId,
        [FromServices] OrganizationsDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await database.Roles
            .Where(role => role.OrganizationId == organizationId)
            .OrderBy(role => role.Name)
            .Select(role => new RoleResponse(role.Id, role.Name, role.Instructions, role.TeamId))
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

        if (!await organizations.HasTeamAsync(address.OrganizationId, request.TeamId, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        var stored = await addOnce.RunAsync(
            address.Id,
            new Role
            {
                Id = address.Id,
                OrganizationId = address.OrganizationId,
                TeamId = request.TeamId,
                Name = name,
                Instructions = instructions,
            },
            cancellationToken);

        return stored.OrganizationId == address.OrganizationId
            && stored.TeamId == request.TeamId
            && stored.Name == name
            && stored.Instructions == instructions
            ? TypedResults.Ok(new RoleResponse(stored.Id, stored.Name, stored.Instructions, stored.TeamId))
            : TypedResults.Conflict();
    }

    /// <summary>Counts from the next session of each agent on.</summary>
    private static async Task<Results<NoContent, NotFound, ValidationProblem>> ChangeAsync(
        [AsParameters] MemberAddress address,
        ChangeRoleRequest request,
        [FromServices] OrganizationsDbContext database,
        CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var instructions = request.Instructions.Trim();
        var errors = Validate(name, instructions);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var changed = await database.Roles
            .Where(role => role.Id == address.Id && role.OrganizationId == address.OrganizationId)
            .ExecuteUpdateAsync(
                role => role.SetProperty(r => r.Name, name).SetProperty(r => r.Instructions, instructions),
                cancellationToken);
        return changed == 1 ? TypedResults.NoContent() : TypedResults.NotFound();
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
