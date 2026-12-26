using Npgsql;

namespace AssemblyPlatform.Data;

/// <summary>
/// An agent in a container can still reach the ports of this machine, so only the password keeps it out of the
/// database. Some installations of PostgreSQL ask nobody on the same machine for one.
/// </summary>
public sealed class DatabasePassword(NpgsqlDataSource dataSource)
{
    /// <summary>Whether the database refuses somebody who guesses.</summary>
    public async Task<bool> IsNeededAsync(CancellationToken cancellationToken)
    {
        var guess = new NpgsqlConnectionStringBuilder(dataSource.ConnectionString)
        {
            Password = Guid.NewGuid().ToString(),
            Pooling = false,
        };
        await using var connection = new NpgsqlConnection(guess.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return false;
        }
        catch (PostgresException exception) when (exception.SqlState is
            PostgresErrorCodes.InvalidPassword or PostgresErrorCodes.InvalidAuthorizationSpecification)
        {
            return true;
        }
    }
}
