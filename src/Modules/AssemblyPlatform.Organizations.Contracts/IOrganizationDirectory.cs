namespace AssemblyPlatform.Organizations.Contracts;

/// <summary>What other modules may ask about organizations.</summary>
public interface IOrganizationDirectory
{
    Task<bool> ExistsAsync(Guid organizationId, CancellationToken cancellationToken);
}
