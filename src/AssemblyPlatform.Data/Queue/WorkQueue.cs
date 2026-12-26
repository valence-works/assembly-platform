using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AssemblyPlatform.Data.Queue;

/// <summary>
/// The PostgreSQL queue. SKIP LOCKED keeps two workers off the same item, and running inside the
/// caller's transaction means a step and the change that caused it are saved together or not at all.
/// </summary>
public sealed class WorkQueue(DatabaseConnection connection, QueueDbContext database)
{
    public const int MaximumAttempts = 5;

    /// <summary>
    /// Adds a step, or gives the one already waiting a fresh start. The update matters even when it
    /// changes nothing: it locks the row, so no worker can run the step before the caller commits. A caller
    /// that also locks the subject must do that first, because the worker does.
    /// </summary>
    public async Task EnqueueAsync(string kind, Guid subjectId, CancellationToken cancellationToken)
    {
        await using var command = Command(
            """
            INSERT INTO queue.items (kind, subject_id, attempts) VALUES ($1, $2, 0)
            ON CONFLICT (kind, subject_id)
            DO UPDATE SET attempts = 0, last_error = NULL, available_at = now()
            """,
            kind,
            subjectId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Steps that failed so often that nobody tries them any more, oldest first.</summary>
    public Task<List<QueueItem>> ListStoppedAsync(CancellationToken cancellationToken) =>
        database.Items
            .AsNoTracking()
            .Where(item => item.Attempts >= MaximumAttempts)
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);

    /// <summary>Gives a stopped step a fresh start. Returns false when it is not stopped, or no longer.</summary>
    public async Task<bool> RestartAsync(long id, CancellationToken cancellationToken)
    {
        await using var command = Command(
            """
            UPDATE queue.items SET attempts = 0, last_error = NULL, available_at = now()
            WHERE id = $1 AND attempts >= $2
            """,
            id,
            MaximumAttempts);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    /// <summary>What the next due item is about. Another worker may take it first.</summary>
    internal async Task<Guid?> FindNextSubjectAsync(CancellationToken cancellationToken)
    {
        await using var command = Command(
            """
            SELECT subject_id FROM queue.items
            WHERE available_at <= now() AND attempts < $1
            ORDER BY available_at, id
            LIMIT 1
            """,
            MaximumAttempts);
        return (Guid?)await command.ExecuteScalarAsync(cancellationToken);
    }

    /// <summary>Removes the next due item about this subject. Rolling back puts it back.</summary>
    internal async Task<QueueItem?> TakeAsync(Guid subjectId, CancellationToken cancellationToken)
    {
        await using var command = Command(
            """
            DELETE FROM queue.items WHERE id = (
                SELECT id FROM queue.items
                WHERE available_at <= now() AND attempts < $1 AND subject_id = $2
                ORDER BY available_at, id
                LIMIT 1
                FOR UPDATE SKIP LOCKED)
            RETURNING id, kind, subject_id, attempts
            """,
            MaximumAttempts,
            subjectId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        return await reader.ReadAsync(cancellationToken)
            ? new QueueItem
            {
                Id = reader.GetInt64(0),
                Kind = reader.GetString(1),
                SubjectId = reader.GetGuid(2),
                Attempts = reader.GetInt32(3),
            }
            : null;
    }

    /// <summary>Delays a failed item, longer each time. After the last attempt it stays for a person to look at.</summary>
    internal async Task RecordFailureAsync(QueueItem item, string error, CancellationToken cancellationToken)
    {
        var delay = TimeSpan.FromSeconds(Math.Pow(2, item.Attempts));
        await using var command = Command(
            """
            UPDATE queue.items SET attempts = attempts + 1, last_error = $2, available_at = now() + $3
            WHERE id = $1
            """,
            item.Id,
            error.Replace("\0", string.Empty, StringComparison.Ordinal),
            delay);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private NpgsqlCommand Command(string sql, params object[] parameters)
    {
        var command = new NpgsqlCommand(sql, connection.Value);
        foreach (var parameter in parameters)
        {
            command.Parameters.AddWithValue(parameter);
        }

        return command;
    }
}
