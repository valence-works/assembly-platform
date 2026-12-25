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
                var granted = await database.RolePermissions
                    .Where(row => row.RoleId == roleId)
                    .ToDictionaryAsync(row => row.Permission, cancellationToken);
                var wanted = permissions.ToHashSet();

                // Rows that stay are left alone. Replacing one would refuse an agent that is waiting to read it.
                database.RemoveRange(granted.Values.Where(row => !wanted.Contains(row.Permission)));
                database.AddRange(wanted.Except(granted.Keys)
                    .Select(permission => new RolePermission { RoleId = roleId, Permission = permission }));
                return await database.SaveChangesAsync(cancellationToken);
            },
            cancellationToken);
}
