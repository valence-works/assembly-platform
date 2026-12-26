using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Hosting;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>
/// The whole application with agents that really run: separate processes that reach it over the network. What
/// they do is scripted, so no account at a vendor is needed.
/// </summary>
public sealed class AgentFixture : PlatformFixture
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("assembly-tests-");
    private readonly int port = FindFreePort();

    public AgentFixture() => UseKestrel(port);

    private string Workspaces => Path.Combine(folder.FullName, "workspaces");

    /// <summary>Makes a new repository with one commit, and returns its address.</summary>
    public async Task<string> CreateRepositoryAsync()
    {
        var path = Path.Combine(folder.FullName, Guid.NewGuid().ToString("N"));
        await TestGit.CreateRepositoryAsync(path);
        return new Uri(path).AbsoluteUri;
    }

    /// <summary>The factory's own client ignores that it should not follow a redirect once there is a real port.</summary>
    public override HttpClient CreateStranger() =>
        new(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = ClientOptions.BaseAddress };

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        folder.Delete(recursive: true);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Agents:AssemblyUrl", $"http://localhost:{port}");
        builder.UseSetting("Agents:WorkspaceFolder", Workspaces);
        builder.UseSetting("Repositories:CheckInterval", "00:00:00");
        string[] programs = ["good", "crash-once", "idle", "never-stop", "cost 3", "missing", "careless"];
        for (var index = 0; index < programs.Length; index++)
        {
            var section = $"Agents:Programs:{index}";
            builder.UseSetting($"{section}:Name", programs[index]);
            builder.UseSetting($"{section}:WithoutContainer", programs[index] == "careless" ? "false" : "true");
            builder.UseSetting($"{section}:Command", programs[index] == "missing" ? "no-such-program" : "dotnet");
            string[] arguments =
                [Path.Combine(AppContext.BaseDirectory, "AssemblyPlatform.SimulatedAgent.dll"), .. $"--{programs[index]}".Split(' ')];
            for (var number = 0; number < arguments.Length; number++)
            {
                builder.UseSetting($"{section}:Arguments:{number}", arguments[number]);
            }
        }
    }

    internal static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
