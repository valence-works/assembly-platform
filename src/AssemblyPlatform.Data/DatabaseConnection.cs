using Npgsql;

namespace AssemblyPlatform.Data;

/// <summary>
/// The single PostgreSQL connection an operation uses. Every module in that operation shares it,
/// which is what lets their changes commit together.
/// </summary>
public sealed class DatabaseConnection(NpgsqlDataSource dataSource) : IAsyncDisposable, IDisposable
{
    public NpgsqlConnection Value { get; } = dataSource.CreateConnection();

    public ValueTask DisposeAsync() => Value.DisposeAsync();

    public void Dispose() => Value.Dispose();
}
