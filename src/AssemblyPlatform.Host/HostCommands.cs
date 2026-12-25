using AssemblyPlatform.Data;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;

namespace AssemblyPlatform.Host;

/// <summary>One-off commands that run instead of the web server.</summary>
internal static class HostCommands
{
    /// <summary>Returns null when the arguments name no command, so the server should start.</summary>
    public static Func<WebApplication, Task>? Find(string[] args) => args switch
    {
        ["migrate", ..] => MigrateAsync,
        ["describe-api", var path, ..] => app => DescribeApiAsync(app, path),
        _ => null,
    };

    private static async Task MigrateAsync(WebApplication app)
    {
        await using var scope = await app.Services.GetRequiredService<PlatformShell>().BeginScopeAsync(default);
        foreach (var database in scope.ServiceProvider.GetServices<ModuleDbContext>())
        {
            await database.Database.MigrateAsync();
        }
    }

    /// <summary>
    /// Writes the OpenAPI file the front end's client is generated from. The standard build-time
    /// generator never activates a shell, so it would leave out every module endpoint. Endpoints
    /// only become visible once the server has started, hence the short start on a free port.
    /// </summary>
    private static async Task DescribeApiAsync(WebApplication app, string path)
    {
        app.Urls.Clear();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        await app.Services.GetRequiredService<PlatformShell>().ActivateAsync(default);
        var document = await app.Services
            .GetRequiredKeyedService<IOpenApiDocumentProvider>("v1")
            .GetOpenApiDocumentAsync();
        await File.WriteAllTextAsync(path, await document.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_1));
        await app.StopAsync();
    }
}
