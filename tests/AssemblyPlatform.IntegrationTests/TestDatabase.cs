using Npgsql;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>Creates an empty PostgreSQL database for one test class and drops it afterwards.</summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private readonly string server =
        Environment.GetEnvironmentVariable("ASSEMBLY_TEST_SERVER")
        ?? "Host=localhost;Username=assembly;Password=assembly";

    private readonly string name = $"assembly_test_{Guid.NewGuid():N}";

    public string ConnectionString => $"{server};Database={name}";

    public Task CreateAsync() => RunOnServerAsync($"CREATE DATABASE {name}");

    public async ValueTask DisposeAsync() => await RunOnServerAsync($"DROP DATABASE IF EXISTS {name} WITH (FORCE)");

    private async Task RunOnServerAsync(string sql)
    {
        await using var connection = new NpgsqlConnection($"{server};Database=postgres;Pooling=false");
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
