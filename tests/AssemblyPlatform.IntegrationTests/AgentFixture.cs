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

    public string Workspaces => Path.Combine(folder.FullName, "workspaces");

    /// <summary>Makes a new repository with one commit, and returns its address.</summary>
    public async Task<string> CreateRepositoryAsync()
    {
        var path = folder.CreateSubdirectory(Guid.NewGuid().ToString("N")).FullName;
        await TestGit.RunAsync(path, "init", "--quiet", "--initial-branch=main");
        await File.WriteAllTextAsync(Path.Combine(path, "README.md"), "Invoices");
        await TestGit.RunAsync(path, "add", ".");
        await TestGit.RunAsync(
            path, "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "commit", "--quiet", "-m", "Start");
        return new Uri(path).AbsoluteUri;
    }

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
        string[] programs = ["good", "crash-once", "idle", "never-stop", "cost 3", "missing"];
        for (var index = 0; index < programs.Length; index++)
        {
            var section = $"Agents:Programs:{index}";
            builder.UseSetting($"{section}:Name", programs[index]);
            builder.UseSetting($"{section}:Command", programs[index] == "missing" ? "no-such-program" : "dotnet");
            string[] arguments =
                [Path.Combine(AppContext.BaseDirectory, "AssemblyPlatform.SimulatedAgent.dll"), .. $"--{programs[index]}".Split(' ')];
            for (var number = 0; number < arguments.Length; number++)
            {
                builder.UseSetting($"{section}:Arguments:{number}", arguments[number]);
            }
        }
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
