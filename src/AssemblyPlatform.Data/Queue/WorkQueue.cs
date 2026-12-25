using Npgsql;

namespace AssemblyPlatform.Data.Queue;

/// <summary>
/// The PostgreSQL queue. SKIP LOCKED keeps two workers off the same item, and running inside the
/// caller's transaction means a step and the change that caused it are saved together or not at all.
/// </summary>
public sealed class WorkQueue(DatabaseConnection connection)
{
    public const int MaximumAttempts = 5;

    /// <summary>Adds a step. Adding the same step again while it is waiting changes nothing.</summary>
    public async Task EnqueueAsync(string kind, Guid subjectId, CancellationToken cancellationToken)
    {
        await using var command = Command(
            """
            INSERT INTO queue.items (kind, subject_id, attempts) VALUES ($1, $2, 0)
            ON CONFLICT (kind, subject_id) DO NOTHING
            """,
            kind,
            subjectId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Locks and removes the next due item. Rolling back puts it back.</summary>
    internal async Task<QueueItem?> TakeAsync(CancellationToken cancellationToken)
    {
        await using var command = Command(
            """
            DELETE FROM queue.items WHERE id = (
                SELECT id FROM queue.items
                WHERE available_at <= now() AND attempts < $1
                ORDER BY available_at, id
                LIMIT 1
                FOR UPDATE SKIP LOCKED)
            RETURNING id, kind, subject_id, attempts
            """,
            MaximumAttempts);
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
            error,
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
