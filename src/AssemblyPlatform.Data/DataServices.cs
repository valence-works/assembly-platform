using AssemblyPlatform.Data.Queue;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace AssemblyPlatform.Data;

public static class DataServices
{
    /// <summary>Registers the shared connection, transaction and queue. Call once, before any module.</summary>
    public static IServiceCollection AddAssemblyData(this IServiceCollection services, string connectionString) =>
        services
            .AddSingleton(_ => NpgsqlDataSource.Create(connectionString))
            .AddSingleton<DatabasePassword>()
            .AddScoped<DatabaseConnection>()
            .AddScoped<DatabaseTransaction>()
            .AddScoped<WorkQueue>()
            .AddScoped<QueueProcessor>()
            .AddModuleDatabase<QueueDbContext>(QueueDbContext.Schema);
}
