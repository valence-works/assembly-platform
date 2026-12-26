using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace AssemblyPlatform.Agents;

/// <param name="ExitCode">Zero when the command succeeded.</param>
/// <param name="Output">What it printed.</param>
/// <param name="Error">What it complained about.</param>
internal sealed record GitResult(int ExitCode, string Output, string Error)
{
    public bool Succeeded => ExitCode == 0;
}

internal static class Git
{
    /// <summary>Runs a git command that has to succeed, and returns what it printed.</summary>
    public static async Task<string> RunAsync(string folder, string[] arguments, CancellationToken cancellationToken)
    {
        var result = await TryRunAsync(folder, arguments, cancellationToken);
        return result.Succeeded
            ? result.Output.Trim()
            : throw new InvalidOperationException($"git {arguments[0]} failed: {result.Error.Trim()}");
    }

    [SuppressMessage(
        "Security",
        "S4036:Searching OS commands in PATH is security-sensitive",
        Justification = "Where git is differs between machines, and agents cannot change the path of Assembly.")]
    public static async Task<GitResult> TryRunAsync(
        string folder,
        string[] arguments,
        CancellationToken cancellationToken)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo("git", ["-C", folder, .. arguments])
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true,
                Environment = { ["GIT_TERMINAL_PROMPT"] = "0" },
            },
        };
        process.Start();
        process.StandardInput.Close();
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var error = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            return new GitResult(process.ExitCode, await output, await error);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
    }
}
