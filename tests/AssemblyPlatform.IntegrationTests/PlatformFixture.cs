using AssemblyPlatform.Data;
using AssemblyPlatform.Host;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>The whole application, with its worker, on a fresh PostgreSQL database.</summary>
public sealed class PlatformFixture : WebApplicationFactory<PlatformShell>, IAsyncLifetime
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
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Assembly", database.ConnectionString);
}
