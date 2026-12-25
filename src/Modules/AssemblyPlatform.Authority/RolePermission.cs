using AssemblyPlatform.Authority.Contracts;

namespace AssemblyPlatform.Authority;

/// <summary>One thing a role may do. Anything without a row is refused.</summary>
internal sealed class RolePermission
{
    public required Guid RoleId { get; init; }
    public required Permission Permission { get; init; }
}
