using AssemblyPlatform.Data;
using AssemblyPlatform.Host;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>The whole application, with its worker, on a fresh PostgreSQL database.</summary>
public class PlatformFixture : WebApplicationFactory<PlatformShell>, IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public async ValueTask InitializeAsync()
    {
        await database.CreateAsync();
        await using var scope = await Services.GetRequiredService<PlatformShell>().BeginScopeAsync(default);
        foreach (var context in scope.ServiceProvider.GetServices<ModuleDbContext>())
        {
            await context.Database.MigrateAsync();
        }
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await database.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>An environment of its own, so that the agents a developer set up never start in a test.</summary>
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder
            .UseEnvironment("Testing")
            .UseSetting("ConnectionStrings:Assembly", database.ConnectionString);
}
