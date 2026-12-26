using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace AssemblyPlatform.Agents;

/// <summary>
/// The container one agent works in. It holds the workspace and what the image brought along, and nothing else of
/// this machine. Its network is open, because an agent needs its vendor.
/// </summary>
internal sealed class AgentContainer : IAsyncDisposable
{
    /// <summary>Where the agent sees its workspace.</summary>
    public const string Workspace = "/workspace";

    /// <summary>The name of this machine inside the container.</summary>
    private const string ThisMachine = "host.docker.internal";

    private readonly string name;

    private AgentContainer(string workspace) => name = WriteName(workspace);

    /// <summary>
    /// Removes what was still at work in this workspace when Assembly was killed. The name belongs to the workspace,
    /// so when that fails, Docker refuses to start a second agent in it. Disposing ends the agent, also when it ignores everything else.
    /// </summary>
    public static async Task<AgentContainer> ClaimAsync(string workspace)
    {
        var container = new AgentContainer(workspace);
        await container.DisposeAsync();
        return container;
    }

    public static Uri FindAssembly(Uri url) =>
        url.IsLoopback ? new UriBuilder(url) { Host = ThisMachine }.Uri : url;

    public static ProcessStartInfo WriteCommand(AgentProgram program, string workspace)
    {
        List<string> arguments =
        [
            "run", "--rm", "--interactive", "--init",
            "--name", WriteName(workspace),

            // A name that is not on this machine may belong to a stranger elsewhere.
            "--pull", "never",
            "--cap-drop", "ALL",
            "--security-opt", "no-new-privileges",
            "--add-host", $"{ThisMachine}:host-gateway",
            "--volume", $"{workspace}:{Workspace}",
            "--workdir", Workspace,
        ];
        if (OperatingSystem.IsLinux())
        {
            // Elsewhere Docker makes the files the agent writes ours by itself.
            arguments.AddRange(["--user", $"{GetUser()}:{GetGroup()}"]);
        }

        // By name only, so that no value is on a command line for others to read.
        arguments.AddRange(program.Environment.SelectMany(variable => new[] { "--env", variable }));
        arguments.Add(program.Image!);
        if (program.Command.Length > 0)
        {
            arguments.Add(program.Command);
        }

        arguments.AddRange(program.Arguments);
        return Docker(arguments);
    }

    public async ValueTask DisposeAsync()
    {
        var command = Docker(["rm", "--force", name]);
        command.RedirectStandardOutput = true;
        command.RedirectStandardError = true;
        using var removal = Process.Start(command)!;
        await Task.WhenAll(removal.StandardOutput.ReadToEndAsync(), removal.StandardError.ReadToEndAsync());
        await removal.WaitForExitAsync();
    }

    [SuppressMessage(
        "Security",
        "S4036:Searching OS commands in PATH is security-sensitive",
        Justification = "Where Docker is differs between machines, and agents cannot change the path of Assembly.")]
    private static ProcessStartInfo Docker(List<string> arguments) => new("docker", arguments);

    private static string WriteName(string workspace) =>
        $"assembly-{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(workspace)))[..32]}";

    [DllImport("libc", EntryPoint = "geteuid")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint GetUser();

    [DllImport("libc", EntryPoint = "getegid")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint GetGroup();
}
