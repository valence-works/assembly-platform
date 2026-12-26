using System.Net.Http.Json;
using AssemblyPlatform.Agents;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>What every program that runs an agent goes through. The agents are real processes with a script.</summary>
public sealed class AgentTests(AgentFixture platform) : IClassFixture<AgentFixture>
{
    private static readonly object RightAway = new { startOfWork = "RightAway" };

    [Fact]
    public async Task Agents_take_an_outcome_from_plan_to_reviewed_commit_by_themselves()
    {
        var team = await TestTeam.CreateRunningAsync(platform, "good", RightAway);

        var outcome = await team.WaitForOutcomeAsync(outcome => outcome.State == "Ready");

        var tasks = await team.ListTasksAsync();
        Assert.Equal(2, tasks.Count);
        foreach (var task in tasks)
        {
            var submissions = await team.ListSubmissionsAsync(task.Id);
            Assert.Equal(["SentBack", "Approved"], submissions.Select(submission => submission.State));
        }

        Assert.All(await team.ListSessionsAsync(), session => Assert.Equal("Finished", session.State));
        Assert.Equal(
            4, (await ReadResultAsync(outcome, "simulated-work.txt")).Split('\n').Length);
    }

    [Fact]
    public async Task A_result_reaches_a_repository_that_is_not_on_GitHub()
    {
        var team = await TestTeam.CreateRunningAsync(platform, "good", RightAway);
        var offered = await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.Commit is not null);
        Assert.Equal(offered.ResultCommit, offered.Delivery!.Commit);
        Assert.Equal("Open", offered.Delivery.State);

        var path = new Uri(Assert.Single(await team.ListRepositoriesAsync()).Url).LocalPath;
        await TestGit.RunAsync(path, "merge", "--quiet", offered.Delivery.Branch);

        Assert.Equal(
            "Accepted", (await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.State == "Merged")).State);
    }

    [Fact]
    public async Task Whoever_takes_over_finds_unfinished_work()
    {
        var team = await TestTeam.CreateRunningAsync(platform, "crash-once", RightAway);

        await team.WaitForOutcomeAsync(outcome => outcome.State == "Ready");

        var crashed = Assert.Single(
            await team.ListSessionsAsync(), session => session is { Purpose: "Build", State: "Failed" });
        Assert.Contains("Simulated crash.", crashed.Problem, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("idle", null)]
    [InlineData("missing", "no-such-program")]
    [InlineData("nowhere", "This agent runs on \"nowhere\", which is not set up on this server.")]
    public async Task The_founder_hears_that_an_agent_does_not_get_anywhere(string program, string? problem)
    {
        var team = await TestTeam.CreateRunningAsync(platform, program, RightAway);

        await team.WaitForOutcomeAsync(outcome => outcome.Obstacle?.Kind == "AgentStuck");

        var building = (await team.ListSessionsAsync()).FindAll(session => session.Purpose == "Build");
        Assert.Equal(["Failed", "Failed"], building.Select(session => session.State));
        Assert.Contains(problem ?? "", building[0].Problem ?? "", StringComparison.Ordinal);
    }

    [Fact]
    public async Task What_a_vendor_reports_counts_towards_the_cap()
    {
        var team = await TestTeam.CreateRunningAsync(
            platform, "cost 3", new { startOfWork = "RightAway", spendingCap = 2 });

        await team.WaitForOutcomeAsync(outcome => outcome.Obstacle?.Kind == "CapReached");

        Assert.Equal(3, (await team.ListTasksAsync())[0].Spent);
    }

    [Fact]
    public async Task Pausing_stops_an_agent_that_would_never_stop()
    {
        var team = await TestTeam.CreateRunningAsync(platform, "never-stop", RightAway);
        var building = await team.WaitForSessionAsync("Build");
        var runs = await team.UseAsync<AgentRuns, AgentRuns>(Task.FromResult);

        await WaitUntilAsync(() => runs.IsRunning(building.Id));

        await team.PauseAsync(isPaused: true);

        await WaitUntilAsync(() => !runs.IsRunning(building.Id));
        Assert.Equal("Stopped", (await team.WaitForSessionAsync("Build")).State);
    }

    /// <summary>A long text does not fit in the pipe to the program, so writing it only ends with the program.</summary>
    [Fact]
    public async Task A_program_that_stops_reading_is_stopped_too()
    {
        const string script =
            """
            answer() { read -r line; id=${line#*\"id\":}; echo "{\"jsonrpc\":\"2.0\",\"id\":${id%%[,\}]*},\"result\":$1}"; }
            answer '{"protocolVersion":1,"agentCapabilities":{"mcpCapabilities":{"http":true}}}'
            answer '{"sessionId":"deaf"}'
            echo ready >&2
            sleep 600
            """;
        var program = new AgentProgram { Name = "deaf", Command = "bash", Arguments = ["-c", script] };
        var process = AgentProcess.Start(program, Path.GetTempPath());
        var work = process.WorkAsync("/", new McpServer("http", "assembly", new("http://localhost"), []), new('x', 200_000));
        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        Assert.False(work.IsCompleted);

        await process.DisposeAsync().AsTask().WaitAsync(
            TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

        Assert.StartsWith("The agent's program stopped unexpectedly.", await work, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nobody_acts_without_the_key_of_a_running_agent()
    {
        using var client = platform.CreateClient();
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        client.DefaultRequestHeaders.Accept.ParseAdd("text/event-stream");
        client.DefaultRequestHeaders.Authorization = new("Bearer", "guess");

        var response = await client.PostAsJsonAsync("agents/mcp", new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "tools/call",
            @params = new { name = "accept_assignment", arguments = new { } },
        });

        Assert.Contains(
            "Refused: this session has ended.", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    private static async Task WaitUntilAsync(Func<bool> isReached)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        while (!isReached())
        {
            Assert.True(DateTime.UtcNow < deadline, "It did not happen.");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }

    private async Task<string> ReadResultAsync(OutcomeView outcome, string file) =>
        await TestGit.RunAsync(
            Path.Combine(platform.Copies, $"{outcome.RepositoryId}.git"),
            "show",
            $"{outcome.ResultCommit}:{file}");
}
