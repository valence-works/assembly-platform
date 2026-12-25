using AssemblyPlatform.Authority.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Authority;

internal sealed class RolePermissions(AuthorityDbContext database) : IRolePermissions
{
    public async Task<bool> AllowAsync(Guid roleId, Permission permission, CancellationToken cancellationToken)
    {
        // FOR SHARE makes taking the permission away wait until the change it allows is saved.
        var granted = await database.RolePermissions
            .FromSql($"""
                SELECT role_id, permission FROM authority.role_permissions
                WHERE role_id = {roleId} AND permission = {permission.ToString()}
                FOR SHARE
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        return granted.Count > 0;
    }
}
