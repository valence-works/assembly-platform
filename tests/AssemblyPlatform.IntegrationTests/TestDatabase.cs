using Npgsql;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>Creates an empty PostgreSQL database for one test class and drops it afterwards.</summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private readonly string server =
        Environment.GetEnvironmentVariable("ASSEMBLY_TEST_SERVER")
        ?? "Host=localhost;Username=assembly_test;Password=assembly_test";

    private readonly string name = $"assembly_test_{Guid.NewGuid():N}";

    public string ConnectionString => $"{server};Database={name}";

    public Task CreateAsync() => RunOnServerAsync($"CREATE DATABASE {name}");

    /// <summary>PostgreSQL refuses while its own maintenance looks at the database, which takes a moment.</summary>
    public async ValueTask DisposeAsync()
    {
        var attemptsLeft = 10;
        while (!await TryDropAsync(isLastAttempt: --attemptsLeft == 0))
        {
            await Task.Delay(200);
        }
    }

    private async Task<bool> TryDropAsync(bool isLastAttempt)
    {
        try
        {
            await RunOnServerAsync($"DROP DATABASE IF EXISTS {name} WITH (FORCE)");
            return true;
        }
        catch (PostgresException exception)
            when (exception.SqlState == PostgresErrorCodes.InsufficientPrivilege && !isLastAttempt)
        {
            return false;
        }
    }

    private async Task RunOnServerAsync(string sql)
    {
        await using var connection = new NpgsqlConnection($"{server};Database=postgres;Pooling=false");
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
