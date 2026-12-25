using AssemblyPlatform.Data;

namespace AssemblyPlatform.Organizations;

/// <summary>Adds a record under an id the caller picked, so repeating the request adds nothing.</summary>
internal sealed class AddOnce(OrganizationsDbContext database, DatabaseTransaction transaction)
{
    /// <summary>Returns the record stored under this id, which on a repeat is the earlier one.</summary>
    public Task<T> RunAsync<T>(Guid id, T record, CancellationToken cancellationToken)
        where T : class =>
        transaction.RunExclusiveAsync(
            id,
            async () =>
            {
                var existing = await database.FindAsync<T>([id], cancellationToken);
                if (existing is not null)
                {
                    return existing;
                }

                database.Add(record);
                await database.SaveChangesAsync(cancellationToken);
                return record;
            },
            cancellationToken);
}
