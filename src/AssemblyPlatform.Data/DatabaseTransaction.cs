using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AssemblyPlatform.Data;

/// <summary>Runs one operation across all modules in one transaction.</summary>
public sealed class DatabaseTransaction(DatabaseConnection connection, IEnumerable<ModuleDbContext> contexts)
{
    /// <summary>Commits when <paramref name="operation"/> returns and rolls back when it throws.</summary>
    public async Task<T> RunAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken)
    {
        if (connection.Value.State != ConnectionState.Open)
        {
            await connection.Value.OpenAsync(cancellationToken);
        }

        await using var transaction = await connection.Value.BeginTransactionAsync(cancellationToken);
        await EnlistAsync(transaction, cancellationToken);

        try
        {
            var result = await operation();
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            // Otherwise a retry would find the rolled back records in memory and take them for saved ones.
            foreach (var context in contexts)
            {
                context.ChangeTracker.Clear();
            }

            throw;
        }
        finally
        {
            await EnlistAsync(null, CancellationToken.None);
        }
    }

    /// <summary>As <see cref="RunAsync{T}"/>, but operations with the same id wait for each other.</summary>
    public Task<T> RunExclusiveAsync<T>(Guid id, Func<Task<T>> operation, CancellationToken cancellationToken) =>
        RunAsync(
            async () =>
            {
                await LockAsync(id, cancellationToken);
                return await operation();
            },
            cancellationToken);

    /// <summary>
    /// Makes operations with the same id wait for each other until the transaction ends. Code that needs
    /// two locks must always take them in the same order.
    /// </summary>
    public async Task LockAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            "SELECT pg_advisory_xact_lock(hashtextextended($1, 0))",
            connection.Value);
        command.Parameters.AddWithValue(id.ToString());
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task EnlistAsync(NpgsqlTransaction? transaction, CancellationToken cancellationToken)
    {
        foreach (var context in contexts)
        {
            await context.Database.UseTransactionAsync(transaction, cancellationToken);
        }
    }
}
