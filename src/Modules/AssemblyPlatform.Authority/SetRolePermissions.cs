using AssemblyPlatform.Authority.Contracts;
using AssemblyPlatform.Data;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Authority;

internal sealed class SetRolePermissions(AuthorityDbContext database, DatabaseTransaction transaction)
{
    public Task RunAsync(Guid roleId, IEnumerable<Permission> permissions, CancellationToken cancellationToken) =>
        transaction.RunExclusiveAsync(
            roleId,
            async () =>
            {
                await database.RolePermissions
                    .Where(granted => granted.RoleId == roleId)
                    .ExecuteDeleteAsync(cancellationToken);
                database.AddRange(permissions.Distinct()
                    .Select(permission => new RolePermission { RoleId = roleId, Permission = permission }));
                return await database.SaveChangesAsync(cancellationToken);
            },
            cancellationToken);
}
