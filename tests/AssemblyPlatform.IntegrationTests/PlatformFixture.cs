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
    public const string SignInKey = "test-key";

    private readonly TestDatabase database = new();
    private readonly DirectoryInfo copies = Directory.CreateTempSubdirectory("assembly-copies-");
    private string cookie = "";

    /// <summary>Where Assembly keeps its own copies of repositories.</summary>
    public string Copies => copies.FullName;

    public virtual async ValueTask InitializeAsync()
    {
        await database.CreateAsync();
        await using var scope = await Services.GetRequiredService<PlatformShell>().BeginScopeAsync(default);
        foreach (var context in scope.ServiceProvider.GetServices<ModuleDbContext>())
        {
            await context.Database.MigrateAsync();
        }

        using var founder = CreateStranger();
        var answer = await founder.GetAsync(new Uri($"sign-in?key={SignInKey}", UriKind.Relative));
        cookie = answer.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await database.DisposeAsync();
        copies.Delete(recursive: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Forgets what a developer's environment says about agents and GitHub, for the reason below.</summary>
    static PlatformFixture()
    {
        foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>()
            .Where(name => name.StartsWith("Agents__", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("GitHub__", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("SignIn__", StringComparison.OrdinalIgnoreCase)))
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    /// <summary>A client that is signed in.</summary>
    public HttpClient CreateFounder()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("Cookie", cookie);
        return client;
    }

    /// <summary>A client that is not signed in. It keeps cookies, so it can.</summary>
    public virtual HttpClient CreateStranger() => CreateClient(new() { AllowAutoRedirect = false });

    /// <summary>An environment of its own, so that the agents a developer set up never start in a test.</summary>
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder
            .UseEnvironment("Testing")
            .UseSetting("SignIn:Key", SignInKey)
            .UseSetting("ConnectionStrings:Assembly", database.ConnectionString)
            .UseSetting("Repositories:Folder", copies.FullName);
}
