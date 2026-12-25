using AssemblyPlatform.Authority.Contracts;
using AssemblyPlatform.Organizations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Authority;

internal sealed record RolePermissionsResponse(IReadOnlyList<Permission> Permissions);

internal sealed record SetRolePermissionsRequest(IReadOnlyList<Permission> Permissions);

internal sealed record RoleAddress(Guid OrganizationId, Guid RoleId);

internal static class PermissionEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var permissions = endpoints
            .MapGroup("api/organizations/{organizationId:guid}/roles/{roleId:guid}/permissions")
            .WithTags("Authority");
        permissions.MapGet("", GetAsync).WithName("getRolePermissions");
        permissions.MapPut("", SetAsync).WithName("setRolePermissions");
    }

    private static async Task<Results<Ok<RolePermissionsResponse>, NotFound>> GetAsync(
        [AsParameters] RoleAddress address,
        [FromServices] AuthorityDbContext database,
        [FromServices] IOrganizationDirectory organizations,
        CancellationToken cancellationToken)
    {
        if (!await organizations.HasRoleAsync(address.OrganizationId, address.RoleId, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok(new RolePermissionsResponse(await database.RolePermissions
            .Where(granted => granted.RoleId == address.RoleId)
            .Select(granted => granted.Permission)
            .ToListAsync(cancellationToken)));
    }

    /// <summary>Replaces everything the role may do.</summary>
    private static async Task<Results<NoContent, NotFound>> SetAsync(
        [AsParameters] RoleAddress address,
        SetRolePermissionsRequest request,
        [FromServices] SetRolePermissions setRolePermissions,
        [FromServices] IOrganizationDirectory organizations,
        CancellationToken cancellationToken)
    {
        if (!await organizations.HasRoleAsync(address.OrganizationId, address.RoleId, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        await setRolePermissions.RunAsync(address.RoleId, request.Permissions, cancellationToken);
        return TypedResults.NoContent();
    }
}
