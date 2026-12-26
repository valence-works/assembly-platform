using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace AssemblyPlatform.Repositories;

/// <param name="ExitCode">Zero when the command succeeded.</param>
/// <param name="Output">What it printed.</param>
/// <param name="Error">What it complained about.</param>
internal sealed record GitResult(int ExitCode, string Output, string Error)
{
    public bool Succeeded => ExitCode == 0;
}

internal static class Git
{
    /// <summary>Long enough to copy a large repository, and an end to a connection that hangs.</summary>
    private static readonly TimeSpan TimeLimit = TimeSpan.FromMinutes(10);

    /// <summary>More than any real complaint. An agent can make git complain without end.</summary>
    private const int LongestError = 100_000;

    /// <summary>Runs a git command that has to succeed, and returns what it printed.</summary>
    public static async Task<string> RunAsync(
        string folder,
        string[] arguments,
        CancellationToken cancellationToken,
        Dictionary<string, string>? environment = null)
    {
        var result = await TryRunAsync(folder, arguments, cancellationToken, environment);
        return result.Succeeded
            ? result.Output.Trim()
            : throw new RepositoryException($"Git could not {arguments[0]}: {result.Error.Trim()}");
    }

    [SuppressMessage(
        "Security",
        "S4036:Searching OS commands in PATH is security-sensitive",
        Justification = "Where git is differs between machines, and agents cannot change the path of Assembly.")]
    public static async Task<GitResult> TryRunAsync(
        string folder,
        string[] arguments,
        CancellationToken cancellationToken,
        Dictionary<string, string>? environment = null)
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
        foreach (var (name, value) in environment ?? [])
        {
            process.StartInfo.Environment[name] = value;
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeLimit);
        process.Start();
        process.StandardInput.Close();
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(limit.Token);
            var error = ReadStartAsync(process.StandardError, limit.Token);
            await process.WaitForExitAsync(limit.Token);
            return new GitResult(process.ExitCode, await output, await error);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            cancellationToken.ThrowIfCancellationRequested();
            throw new RepositoryException(
                $"Git gave up on {arguments[0]}, which took longer than {TimeLimit.TotalMinutes} minutes.");
        }
    }

    /// <summary>Reads everything, so that git can go on, but keeps only the start.</summary>
    private static async Task<string> ReadStartAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        var start = new StringBuilder();
        var buffer = new char[4096];
        while (await reader.ReadAsync(buffer, cancellationToken) is var length and > 0)
        {
            start.Append(buffer, 0, Math.Min(length, LongestError - start.Length));
        }

        return start.ToString();
    }
}
