using System.Diagnostics;
using AssemblyPlatform.Repositories.Contracts;
using AssemblyPlatform.Work.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AssemblyPlatform.Agents;

/// <summary>Lets one agent do the work of one session, from its briefing to its last report.</summary>
internal sealed partial class AgentRun(
    IOptions<AgentSettings> settings,
    Preparation preparation,
    IAgentSessions sessions,
    AgentRuns runs,
    ILogger<AgentRun> logger)
{
    private static readonly TimeSpan ReportInterval = TimeSpan.FromSeconds(5);

    /// <exception cref="OperationCanceledException">Assembly stops. The session is left as it is.</exception>
    public async Task RunAsync(ActiveSession session, CancellationToken stopping)
    {
        // The list of sessions may be a moment old, and this one may have ended since.
        if (!await sessions.ReportAsync(session.Id, new SessionReport(session.Spent, WasActive: true), stopping))
        {
            return;
        }

        SessionEnd ending;
        try
        {
            ending = await WorkAsync(session, stopping);
        }
        catch (Exception exception) when (!stopping.IsCancellationRequested)
        {
            ending = new SessionEnd(session.Spent, exception.Message);
        }

        await sessions.EndAsync(session.Id, ending, stopping);
    }

    private async Task<SessionEnd> WorkAsync(ActiveSession session, CancellationToken stopping)
    {
        using var work = await preparation.PrepareAsync(session, stopping);
        var isContained = work.Program.Image is not null;
        var folder = work.Workspace.Folder;
        var code = isContained ? AgentContainer.FindCode(folder) : new CodeLocation(folder);
        var (key, signOut) = runs.SignIn(new SignedInAgent(session.Id, work.Briefing, work.Workspace, code));
        using (signOut)
        {
            if (!isContained)
            {
                LogUncontained(work.Program.Name);
            }

            await using var container = isContained ? new AgentContainer(folder) : null;
            await using var process = AgentProcess.Start(AgentCommand.Write(work.Program, folder));
            var ending = process.WorkAsync(
                isContained ? AgentContainer.Workspace : folder,
                DescribeAssembly(isContained, key),
                work.Instructions);
            return await WatchAsync(session, work.Program, process, ending, stopping);
        }
    }

    [LoggerMessage(
        LogLevel.Warning,
        "An agent starts on {Program} without a container. It can read and do everything Assembly can, "
        + "including the token for GitHub.")]
    private partial void LogUncontained(string program);

    /// <summary>Reports until the agent is done or has to stop.</summary>
    private async Task<SessionEnd> WatchAsync(
        ActiveSession session,
        AgentProgram program,
        AgentProcess process,
        Task<string?> ending,
        CancellationToken stopping)
    {
        var watch = Stopwatch.StartNew();
        while (await Task.WhenAny(ending, Task.Delay(ReportInterval, stopping)) != ending)
        {
            stopping.ThrowIfCancellationRequested();
            var report = new SessionReport(CountSpent(), process.TakeActivity());
            if (!await sessions.ReportAsync(session.Id, report, stopping))
            {
                return new SessionEnd(CountSpent(), null);
            }
        }

        return new SessionEnd(CountSpent(), await ending);

        decimal CountSpent() =>
            session.Spent + (process.Cost ?? (decimal)watch.Elapsed.TotalMinutes * program.DollarsPerMinute);
    }

    private McpServer DescribeAssembly(bool isContained, string key) =>
        new(
            "http",
            "assembly",
            new Uri(
                isContained ? AgentContainer.FindAssembly(settings.Value.AssemblyUrl) : settings.Value.AssemblyUrl,
                AssemblyTools.Path),
            [new HttpHeader("Authorization", $"Bearer {key}")]);
}
