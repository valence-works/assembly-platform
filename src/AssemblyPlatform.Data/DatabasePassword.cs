using Npgsql;

namespace AssemblyPlatform.Data;

/// <summary>
/// An agent in a container can still reach the ports of this machine, so only the password keeps it out of the
/// database. Some installations of PostgreSQL ask nobody on the same machine for one.
/// </summary>
public sealed class DatabasePassword(NpgsqlDataSource dataSource)
{
    /// <summary>What this repository once told everybody to use, and what nobody uses.</summary>
    private static readonly string[] Guesses = ["assembly", "a guess"];

    /// <summary>Whether the database refuses somebody who guesses.</summary>
    public async Task<bool> IsNeededAsync(CancellationToken cancellationToken)
    {
        foreach (var guess in Guesses)
        {
            if (await IsAcceptedAsync(guess, cancellationToken))
            {
                return false;
            }
        }

        return true;
    }

    private async Task<bool> IsAcceptedAsync(string password, CancellationToken cancellationToken)
    {
        var settings = new NpgsqlConnectionStringBuilder(dataSource.ConnectionString)
        {
            Password = password,
            Pooling = false,
        };
        await using var connection = new NpgsqlConnection(settings.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return true;
        }
        catch (PostgresException exception) when (exception.SqlState is
            PostgresErrorCodes.InvalidPassword or PostgresErrorCodes.InvalidAuthorizationSpecification)
        {
            return false;
        }
    }
}
