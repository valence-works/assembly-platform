namespace AssemblyPlatform.IntegrationTests;

/// <summary>
/// One outcome that everything goes wrong with. Assembly and its agents are real programs, and what the agents do is
/// scripted.
/// </summary>
public sealed class RestartTests
{
    [Fact]
    public async Task An_outcome_survives_killed_servers_a_stalled_builder_and_one_that_approves_itself()
    {
        await using var server = await ServerProcess.StartAsync(
            ("good", []),
            ("stall", ["--stall"]),
            ("eager", ["--crash-once", "--approve-own"]));
        var team = await TestTeam.CreateRunningAsync(
            server.Founder, await server.CreateRepositoryAsync(), new { startOfWork = "RightAway" }, "stall", "stall");
        var stalled = await team.WaitForSessionAsync("Build", seconds: 60);
        await WaitForStartsAsync(server, 1);

        await server.KillAndRestartAsync();

        // The same session goes on, with a new process.
        await WaitForStartsAsync(server, 2);
        Assert.Equal(stalled, Assert.Single(await team.ListSessionsAsync(), session => session.Purpose == "Build"));

        var other = (await team.ListAgentsOnAsync("stall")).Single(id => id != stalled.AgentId);
        await team.PickProgramAsync(other, "eager");
        await team.PickProgramAsync(stalled.AgentId, "good"); // It has the second task too.
        (await team.InterveneAsync("ReplaceAgent", stalled.TaskId)).EnsureSuccessStatusCode();
        await team.WaitForSessionAsync("Review", seconds: 60);
        // Killed before it ended, the builder would submit another version.
        await team.WaitForEndAsync(await team.WaitForSessionAsync("Build", number: 2));
        await server.KillAndRestartAsync();
        var outcome = await team.WaitForOutcomeAsync(outcome => outcome.State == "Ready");

        var building = (await team.ListSessionsAsync())
            .FindAll(session => session.Purpose == "Build" && session.TaskId == stalled.TaskId);
        Assert.Equal("Stopped", Assert.Single(building, session => session.AgentId == stalled.AgentId).State);
        // Finishing the first time means that it found the work of the one before, because otherwise it crashes.
        Assert.All(building.Where(session => session.AgentId == other), session => Assert.Equal("Finished", session.State));
        Assert.Contains(
            await team.ListRequestsAsync(),
            request => request is
            {
                Action: "ApproveReview",
                Refusal: "You worked on this task, so another agent has to review it.",
            } && request.AgentId == other);
        Assert.Equal(4, (await ReadResultAsync(server, outcome)).Split('\n').Length);
    }

    /// <summary>A stalled builder leaves a line each time that it starts.</summary>
    private static async Task WaitForStartsAsync(ServerProcess server, int count)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(60);
        while (CountStarts(server) != count)
        {
            Assert.True(DateTime.UtcNow < deadline, $"The builder started {CountStarts(server)} times.");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }

    private static int CountStarts(ServerProcess server) =>
        Directory.Exists(server.Workspaces)
            ? Directory.GetFiles(server.Workspaces, "draft.txt", SearchOption.AllDirectories)
                .Sum(draft => File.ReadAllLines(draft).Length)
            : 0;

    private static Task<string> ReadResultAsync(ServerProcess server, OutcomeView outcome) =>
        TestGit.RunAsync(
            Path.Combine(server.Copies, $"{outcome.RepositoryId}.git"),
            "show",
            $"{outcome.ResultCommit}:simulated-work.txt");
}
