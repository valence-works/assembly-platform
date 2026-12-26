using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using AssemblyPlatform.Repositories.Contracts;

namespace AssemblyPlatform.Agents;

/// <summary>
/// The container one agent works in. It holds the workspace and what the image brought along, and nothing else of
/// this machine. Its network is open, because an agent needs its vendor. Disposing ends the agent, also when it
/// ignores everything else.
/// </summary>
/// <remarks>Its name belongs to the workspace, so Docker refuses to start a second agent in one.</remarks>
internal sealed class AgentContainer(string workspace) : IAsyncDisposable
{
    /// <summary>Where the agent sees its workspace.</summary>
    public const string Workspace = "/workspace";

    /// <summary>The name of this machine inside the container.</summary>
    private const string ThisMachine = "host.docker.internal";

    /// <summary>Says which workspace of this machine a container has.</summary>
    private const string Label = "assembly.workspace";

    /// <summary>Ends agents that were still at work when Assembly was killed.</summary>
    /// <param name="workspaces">The folder that holds every workspace. Another Assembly has another one.</param>
    public static async Task RemoveLeftoversAsync(string workspaces)
    {
        string containers;
        try
        {
            containers = await RunAsync(
                ["ps", "--filter", $"label={Label}", "--format", $"{{{{.ID}}}} {{{{.Label \"{Label}\"}}}}"]);
        }
        catch (Win32Exception)
        {
            return; // Docker is not here, so its containers are not either.
        }

        var inside = Path.TrimEndingDirectorySeparator(workspaces) + Path.DirectorySeparatorChar;
        foreach (var container in containers.Split('\n'))
        {
            if (container.Split(' ', 2) is [var id, var workspace]
                && workspace.StartsWith(inside, StringComparison.Ordinal))
            {
                await RunAsync(["rm", "--force", id]);
            }
        }
    }

    /// <summary>
    /// Git in the container serves the code, so that a link which the agent made leads to nothing of this machine.
    /// "./" is its workspace. Without the variable, git there only serves the newest commit of a branch.
    /// </summary>
    public static CodeLocation FindCode(string workspace) =>
        new("./", $"docker exec --interactive --env GIT_PROTOCOL {WriteName(workspace)} git upload-pack");

    public static Uri FindAssembly(Uri url) =>
        url.IsLoopback ? new UriBuilder(url) { Host = ThisMachine }.Uri : url;

    public static ProcessStartInfo WriteCommand(AgentProgram program, string workspace)
    {
        List<string> arguments =
        [
            "run", "--rm", "--interactive", "--init",
            "--name", WriteName(workspace),
            "--label", $"{Label}={workspace}",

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

    public async ValueTask DisposeAsync() => await RunAsync(["rm", "--force", WriteName(workspace)]);

    /// <summary>Returns what Docker printed. When Docker fails, starting an agent says why.</summary>
    private static async Task<string> RunAsync(List<string> arguments)
    {
        var command = Docker(arguments);
        command.RedirectStandardOutput = true;
        command.RedirectStandardError = true;
        using var docker = Process.Start(command)!;
        var output = docker.StandardOutput.ReadToEndAsync();
        await Task.WhenAll(output, docker.StandardError.ReadToEndAsync(), docker.WaitForExitAsync());
        return await output;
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
