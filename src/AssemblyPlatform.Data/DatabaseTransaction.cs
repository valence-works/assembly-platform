using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AssemblyPlatform.Data;

/// <summary>Runs one operation across all modules in one transaction.</summary>
public sealed class DatabaseTransaction(DatabaseConnection connection, IEnumerable<ModuleDbContext> contexts)
{
    private bool isRunning;

    /// <summary>
    /// Commits when <paramref name="operation"/> returns and rolls back when it throws. Inside another
    /// operation it becomes part of that one, so an exception from it must not be caught there.
    /// </summary>
    public async Task<T> RunAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken)
    {
        if (isRunning)
        {
            return await operation();
        }

        isRunning = true;
        try
        {
            return await RunNewAsync(operation, cancellationToken);
        }
        finally
        {
            isRunning = false;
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

    private async Task<T> RunNewAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken)
    {
        if (connection.Value.State != ConnectionState.Open)
        {
            await connection.Value.OpenAsync(cancellationToken);
        }

        await using var transaction = await connection.Value.BeginTransactionAsync(cancellationToken);
        await EnlistAsync(transaction, cancellationToken);
        ForgetLoadedRecords();

        try
        {
            var result = await operation();
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            ForgetLoadedRecords();
            throw;
        }
        finally
        {
            await EnlistAsync(null, CancellationToken.None);
        }
    }

    /// <summary>
    /// Entity Framework prefers records it holds in memory over what the database says. Those may be out of
    /// date when a transaction starts, and were never saved when one fails.
    /// </summary>
    private void ForgetLoadedRecords()
    {
        foreach (var context in contexts)
        {
            context.ChangeTracker.Clear();
        }
    }

    private async Task EnlistAsync(NpgsqlTransaction? transaction, CancellationToken cancellationToken)
    {
        foreach (var context in contexts)
        {
            await context.Database.UseTransactionAsync(transaction, cancellationToken);
        }
    }
}
