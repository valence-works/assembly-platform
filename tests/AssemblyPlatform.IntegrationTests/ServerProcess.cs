using System.Diagnostics;
using System.Reflection;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>Assembly as a program of its own, so that a test can kill it like a power cut would.</summary>
internal sealed class ServerProcess : IAsyncDisposable
{
    private static readonly string Program = typeof(ServerProcess).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(metadata => metadata.Key == "HostProgram").Value!;

    private readonly TestDatabase database = new();
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("assembly-server-");
    private readonly Uri address = new($"http://localhost:{AgentFixture.FindFreePort()}");
    private readonly Dictionary<string, string> settings;
    private Process? process;

    private readonly string urls;

    /// <param name="image">The image agents run in, or null to run them without a container.</param>
    /// <param name="programs">What agents can run on: a name, with the habits of the simulated agent.</param>
    private ServerProcess(string? image, params (string Name, string[] Habits)[] programs)
    {
        DeveloperSettings.Forget();
        // Containers do not come in through localhost.
        urls = image is null ? address.AbsoluteUri : $"http://*:{address.Port}";
        settings = new()
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Testing",
            ["ConnectionStrings__Assembly"] = database.ConnectionString,
            ["SignIn__Key"] = PlatformFixture.SignInKey,
            ["Repositories__Folder"] = Copies,
            ["Agents__AssemblyUrl"] = address.AbsoluteUri,
            ["Agents__WorkspaceFolder"] = Workspaces,
        };
        foreach (var (index, program) in programs.Index())
        {
            settings[$"Agents__Programs__{index}__Name"] = program.Name;
            settings[$"Agents__Programs__{index}__Command"] = "dotnet";
            settings[$"Agents__Programs__{index}__{(image is null ? "WithoutContainer" : "Image")}"] = image ?? "true";
            var programFolder = image is null ? AppContext.BaseDirectory : "/agent";
            string[] arguments = [Path.Combine(programFolder, "AssemblyPlatform.SimulatedAgent.dll"), .. program.Habits];
            foreach (var (number, argument) in arguments.Index())
            {
                settings[$"Agents__Programs__{index}__Arguments__{number}"] = argument;
            }
        }

        Founder = new() { BaseAddress = address };
    }

    /// <summary>A client that is signed in, also after a restart.</summary>
    public HttpClient Founder { get; }

    public string Copies => Path.Combine(folder.FullName, "copies");
    public string Workspaces => Path.Combine(folder.FullName, "workspaces");

    public static Task<ServerProcess> StartAsync(params (string Name, string[] Habits)[] programs) =>
        StartAsync(new ServerProcess(image: null, programs));

    /// <summary>Its agents work in containers.</summary>
    public static Task<ServerProcess> StartContainedAsync(string image, params (string Name, string[] Habits)[] programs) =>
        StartAsync(new ServerProcess(image, programs));

    private static async Task<ServerProcess> StartAsync(ServerProcess server)
    {
        try
        {
            await server.PrepareAsync();
            return server;
        }
        catch
        {
            await server.DisposeAsync();
            throw;
        }
    }

    /// <summary>Stops it without a chance to finish anything, and starts it again.</summary>
    public async Task KillAndRestartAsync()
    {
        await KillAsync();
        await StartAsync();
    }

    public async Task<string> CreateRepositoryAsync()
    {
        var path = Path.Combine(folder.FullName, "repository");
        await TestGit.CreateRepositoryAsync(path);
        return new Uri(path).AbsoluteUri;
    }

    public async ValueTask DisposeAsync()
    {
        await KillAsync();
        Founder.Dispose();
        await database.DisposeAsync();
        folder.Delete(recursive: true);
    }

    private async Task PrepareAsync()
    {
        await database.CreateAsync();
        using var migration = Run("migrate");
        await migration.WaitForExitAsync();
        Assert.Equal(0, migration.ExitCode);
        await StartAsync();
        await Founder.GetAsync(new Uri($"sign-in?key={PlatformFixture.SignInKey}", UriKind.Relative));
    }

    private async Task StartAsync()
    {
        process = Run("--urls", urls);
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        while (!await IsUpAsync())
        {
            Assert.True(DateTime.UtcNow < deadline && !process.HasExited, "Assembly did not start.");
            await Task.Delay(100);
        }
    }

    private async Task<bool> IsUpAsync()
    {
        try
        {
            using var _ = await Founder.GetAsync(new Uri("api/organizations", UriKind.Relative));
            return true;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    private async Task KillAsync()
    {
        if (process is not null)
        {
            process.Kill();
            await process.WaitForExitAsync();
            process.Dispose();
            process = null;
        }
    }

    private Process Run(params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet", [Program, .. arguments])
        {
            WorkingDirectory = Path.GetDirectoryName(Program),
        };
        foreach (var (name, value) in settings)
        {
            start.Environment[name] = value;
        }

        return Process.Start(start)!;
    }
}
