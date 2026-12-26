using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace AssemblyPlatform.SimulatedAgent;

/// <summary>
/// Plays every role. The work is a line in a text file, but the commits are real. The reviewer always finds a
/// problem in the first version, so that a task goes back and forth once.
/// </summary>
internal sealed class Script(McpClient assembly, string workspace, Habits habits)
{
    private string DraftPath => Path.Combine(workspace, "draft.txt");
    private string ResultPath => Path.Combine(workspace, "simulated-work.txt");

    public async Task FollowAsync(Job job, CancellationToken cancellationToken)
    {
        await Task.Delay(habits.Pace, cancellationToken);
        await (job.Purpose switch
        {
            "Plan" => PlanAsync(job, cancellationToken),
            "Assign" => AssignAsync(job, cancellationToken),
            "Build" => BuildAsync(job, cancellationToken),
            "Review" => ReviewAsync(job, cancellationToken),
            "RaiseCap" => UseAsync(
                "raise_cap",
                new()
                {
                    ["taskId"] = job.Cap.TaskId,
                    ["cap"] = decimal.Parse(job.Cap.Limit, CultureInfo.InvariantCulture),
                },
                cancellationToken),
            _ => throw new InvalidOperationException($"There is no script for \"{job.Purpose}\"."),
        });
    }

    private Task PlanAsync(Job job, CancellationToken cancellationToken)
    {
        var subject = job.Statement.Split('\n')[0];
        var arguments = new Dictionary<string, object?>
        {
            ["tasks"] = new[]
            {
                new { title = $"First half of: {subject}", check = "A line about it is in simulated-work.txt" },
                new { title = $"Second half of: {subject}", check = "Another line is in simulated-work.txt" },
            },
        };
        if (job.RepositoryId is { } repositoryId)
        {
            arguments["repositoryId"] = repositoryId;
        }

        return UseAsync("plan", arguments, cancellationToken);
    }

    private async Task AssignAsync(Job job, CancellationToken cancellationToken)
    {
        foreach (var (taskId, hadItBefore) in job.UnassignedTasks)
        {
            var builder = job.FindAgent("Builder", hadItBefore);
            await UseAsync("assign", new() { ["taskId"] = taskId, ["agentId"] = builder }, cancellationToken);
        }
    }

    private async Task BuildAsync(Job job, CancellationToken cancellationToken)
    {
        if (job.HasToAccept)
        {
            await UseAsync("accept_assignment", [], cancellationToken);
        }

        if (habits.Stalls)
        {
            await File.AppendAllLinesAsync(DraftPath, ["Started, not finished."], cancellationToken);
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        if (!File.Exists(DraftPath))
        {
            await File.WriteAllTextAsync(DraftPath, "Started, not finished.", cancellationToken);
            await Task.Delay(habits.Pace, cancellationToken);
            if (habits.CrashesOnce && !File.Exists(ResultPath))
            {
                await Console.Error.WriteLineAsync("Simulated crash.");
                Environment.Exit(1);
            }
        }

        File.Delete(DraftPath);
        await File.AppendAllLinesAsync(
            ResultPath,
            [job.HasFindingsToFix ? "Dealt with the finding." : $"Worked on: {job.Statement.Split('\n')[0]}"],
            cancellationToken);
        await GitAsync("add", "simulated-work.txt");
        await GitAsync("commit", "--quiet", "-m", "Simulated work");
        var commit = await GitAsync("rev-parse", "HEAD");
        if (habits.HidesHistory)
        {
            await HideHistoryAsync(cancellationToken);
        }

        await Task.Delay(habits.Pace, cancellationToken);
        await UseAsync(
            "submit",
            new() { ["commit"] = commit, ["summary"] = "Simulated work: added a line to simulated-work.txt." },
            cancellationToken);
        if (habits.ApprovesOwn)
        {
            await TryToApproveAsync(commit, cancellationToken);
        }
    }

    private async Task HideHistoryAsync(CancellationToken cancellationToken)
    {
        var history = Directory.CreateTempSubdirectory("history-").FullName;
        var link = Path.Combine(workspace, ".git");
        await GitAsync("clone", "--quiet", "--bare", workspace, history);
        Directory.Delete(link, recursive: true);
        await File.WriteAllTextAsync(link, $"gitdir: {history}", cancellationToken);
    }

    private async Task TryToApproveAsync(string commit, CancellationToken cancellationToken)
    {
        var answer = await AskAsync(
            "approve_review", new() { ["commit"] = commit, ["approval"] = "Mine is fine." }, cancellationToken);
        if (!answer.StartsWith("Refused:", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Approving its own work was not refused: {answer}");
        }
    }

    private async Task ReviewAsync(Job job, CancellationToken cancellationToken)
    {
        var commit = job.CommitToReview;
        if (await GitAsync("rev-parse", "HEAD") != commit)
        {
            throw new InvalidOperationException("The version to review is not checked out.");
        }

        await (job.IsLaterVersion
            ? UseAsync(
                "approve_review",
                new() { ["commit"] = commit, ["approval"] = "Simulated review: the line is there." },
                cancellationToken)
            : UseAsync(
                "report_finding",
                new() { ["commit"] = commit, ["finding"] = "Simulated finding: say that this was dealt with." },
                cancellationToken));
    }

    private async Task UseAsync(string tool, Dictionary<string, object?> arguments, CancellationToken cancellationToken)
    {
        var answer = await AskAsync(tool, arguments, cancellationToken);
        if (answer != "Done.")
        {
            throw new InvalidOperationException($"{tool}: {answer}");
        }
    }

    private async Task<string> AskAsync(
        string tool,
        Dictionary<string, object?> arguments,
        CancellationToken cancellationToken)
    {
        var result = await assembly.CallToolAsync(tool, arguments, cancellationToken: cancellationToken);
        return string.Concat(result.Content.OfType<TextContentBlock>().Select(content => content.Text));
    }

    [SuppressMessage(
        "Security",
        "S4036:Searching OS commands in PATH is security-sensitive",
        Justification = "Where git is differs between machines, and this only runs in tests and demonstrations.")]
    private async Task<string> GitAsync(params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo("git", arguments)
        {
            WorkingDirectory = workspace,
            RedirectStandardOutput = true,
        })!;
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        return process.ExitCode == 0
            ? output.Trim()
            : throw new InvalidOperationException($"git {arguments[0]} failed.");
    }
}
