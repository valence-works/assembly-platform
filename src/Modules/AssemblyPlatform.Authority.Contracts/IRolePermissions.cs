namespace AssemblyPlatform.Authority.Contracts;

public interface IRolePermissions
{
    /// <summary>
    /// Call this inside the transaction that makes the change. A permission found here cannot be taken
    /// away until that transaction ends.
    /// </summary>
    Task<bool> AllowAsync(Guid roleId, Permission permission, CancellationToken cancellationToken);
}
