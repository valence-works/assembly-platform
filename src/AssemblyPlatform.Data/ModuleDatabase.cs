using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AssemblyPlatform.Data;

public static class ModuleDatabase
{
    /// <summary>Registers a module's tables on the operation's shared connection.</summary>
    public static IServiceCollection AddModuleDatabase<TContext>(this IServiceCollection services, string schema)
        where TContext : ModuleDbContext
    {
        services.AddDbContext<TContext>((provider, options) =>
            options.UseModuleSchema(provider.GetRequiredService<DatabaseConnection>().Value, schema));

        return services.AddScoped<ModuleDbContext>(provider => provider.GetRequiredService<TContext>());
    }

    /// <summary>Options for the <c>dotnet ef</c> tool, which never connects when adding a migration.</summary>
    public static DbContextOptions<TContext> DesignTimeOptions<TContext>(string schema)
        where TContext : ModuleDbContext
    {
        var options = new DbContextOptionsBuilder<TContext>();
        options.UseModuleSchema(new Npgsql.NpgsqlConnection("Host=design-time"), schema);
        return options.Options;
    }

    private static void UseModuleSchema(this DbContextOptionsBuilder options, DbConnection connection, string schema) =>
        options
            .UseNpgsql(connection, postgres => postgres.MigrationsHistoryTable("migrations", schema))
            .UseSnakeCaseNamingConvention();
}
