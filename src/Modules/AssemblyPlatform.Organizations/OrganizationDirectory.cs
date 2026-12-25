using AssemblyPlatform.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Organizations;

internal sealed class OrganizationDirectory(OrganizationsDbContext database) : IOrganizationDirectory
{
    public Task<bool> ExistsAsync(Guid organizationId, CancellationToken cancellationToken) =>
        database.Organizations.AnyAsync(organization => organization.Id == organizationId, cancellationToken);
}
