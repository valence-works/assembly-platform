using System.Net;
using AssemblyPlatform.Data;
using AssemblyPlatform.Work;
using AssemblyPlatform.Work.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>What happens when agents cost too much, go quiet, are replaced or have to stop.</summary>
public sealed class LimitTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    private static readonly string Commit = new('a', 40);

    [Fact]
    public async Task An_agent_stops_at_the_cap_until_the_founder_raises_it()
    {
        var (team, building) = await StartBuildingAsync(new { startOfWork = "RightAway", spendingCap = 2 });
        Assert.True(await team.ReportAsync(building, 1.99m));

        Assert.False(await team.ReportAsync(building, 2.01m));
        await team.WaitForWorkerAsync();

        Assert.False((await SubmitAsync(team, building)).Accepted);
        Assert.Equal(
            new ObstacleView("CapReached", building.TaskId, "\"Write the file\" reached its cap of $2.00."),
            (await team.GetOutcomeAsync()).Obstacle);
        Assert.Single(await team.ListSessionsAsync(), session => session.Purpose == "Build");
        Assert.Equal(HttpStatusCode.Conflict, (await RaiseAsync(team, building, 2)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await RaiseAsync(team, building, 4)).StatusCode);
        var next = await team.WaitForSessionAsync("Build", number: 2);
        Assert.True(await team.ReportAsync(next, 1.98m));
        Assert.False(await team.ReportAsync(next, 1.99m));
        Assert.Equal((4m, 4m), (await team.ListTasksAsync()).Select(task => (task.Cap, task.Spent)).Single());
    }

    [Fact]
    public async Task The_lead_raises_a_cap_as_far_as_the_rules_allow()
    {
        var (team, building) = await StartBuildingAsync(
            new { startOfWork = "RightAway", spendingCap = 2, leadMayRaiseCapTo = 3 });
        var task = building.TaskId!.Value;
        await team.ReportAsync(building, 2);
        var raising = await team.WaitForSessionAsync("RaiseCap");

        var tooFar = await team.ActAsync(raising, (lead, request) => lead.RaiseCapAsync(request, task, 4, default));
        var allowed = await team.ActAsync(raising, (lead, request) => lead.RaiseCapAsync(request, task, 3, default));
        await team.EndSessionAsync(raising);

        Assert.Equal("Only the founder may raise the cap that far.", tooFar.Refusal);
        Assert.True(allowed.Accepted, allowed.Refusal);
        await team.ReportAsync(await team.WaitForSessionAsync("Build", number: 2), 1);
        await team.WaitForWorkerAsync();
        Assert.Equal("CapReached", (await team.GetOutcomeAsync()).Obstacle?.Kind);
    }

    [Fact]
    public async Task The_founder_decides_when_the_lead_does_not_raise_the_cap()
    {
        var (team, building) = await StartBuildingAsync(
            new { startOfWork = "RightAway", spendingCap = 2, leadMayRaiseCapTo = 3 });
        await team.ReportAsync(building, 2);

        await team.EndSessionAsync(await team.WaitForSessionAsync("RaiseCap"));
        await team.EndSessionAsync(await team.WaitForSessionAsync("RaiseCap", number: 2));
        await team.WaitForWorkerAsync();

        Assert.Equal("CapReached", (await team.GetOutcomeAsync()).Obstacle?.Kind);
        Assert.DoesNotContain(await team.ListSessionsAsync(), session => session.State == "Active");
    }

    [Fact]
    public async Task A_replaced_agent_can_do_nothing_and_another_goes_on()
    {
        var (team, building) = await StartBuildingAsync(new { startOfWork = "RightAway" });
        var (_, successor) = await team.AddAgentAsync("Submit");

        await team.InterveneAsync("ReplaceAgent", building.TaskId);

        Assert.Equal("This session has ended. Stop working.", (await SubmitAsync(team, building)).Refusal);
        Assert.False(await team.ReportAsync(building, 1));
        await team.EndSessionAsync(building, spent: 1.5m);
        Assert.Equal(1.5m, Assert.Single(await team.ListTasksAsync()).Spent);
        await AssignAsync(team, building.TaskId!.Value, successor, number: 2);
        var next = await team.WaitForSessionAsync("Build", number: 2);
        Assert.Equal(successor, next.AgentId);
        await team.ActAsync(next, (agent, request) => agent.AcceptAssignmentAsync(request, default));
        Assert.True((await SubmitAsync(team, next)).Accepted);
    }

    [Fact]
    public async Task A_quiet_agent_is_restarted_once_and_then_the_founder_decides()
    {
        var (team, _) = await StartBuildingAsync(new { startOfWork = "RightAway" });
        await FallQuietAsync(team, number: 1);
        await FallQuietAsync(team, number: 2);
        await team.WaitForWorkerAsync();
        Assert.Equal("AgentStuck", (await team.GetOutcomeAsync()).Obstacle?.Kind);

        await team.InterveneAsync("TryAgain");

        Assert.Equal("Active", (await team.WaitForSessionAsync("Build", number: 3)).State);
        await team.WaitForWorkerAsync();
        Assert.Null((await team.GetOutcomeAsync()).Obstacle);
    }

    [Fact]
    public async Task The_lead_replaces_a_stuck_agent_when_the_rules_say_so()
    {
        var (team, building) = await StartBuildingAsync(
            new { startOfWork = "RightAway", stuckAgent = "LeadReplaces" });
        await team.EndSessionAsync(building, "The agent crashed.");
        await team.EndSessionAsync(await team.WaitForSessionAsync("Build", number: 2), "The agent crashed.");

        await team.WaitForSessionAsync("Assign", number: 2);

        Assert.Null(Assert.Single(await team.ListTasksAsync()).Assignment);
        Assert.Null((await team.GetOutcomeAsync()).Obstacle);
    }

    [Fact]
    public async Task A_lead_that_gets_nowhere_does_not_go_on_forever()
    {
        var (team, building) = await StartBuildingAsync(new { startOfWork = "RightAway" }, taskCount: 2);
        for (var number = 2; number <= 3; number++)
        {
            await AssignAsync(team, building.TaskId!.Value, building.AgentId, number);
        }

        await team.WaitForWorkerAsync();

        Assert.Equal("AgentStuck", (await team.GetOutcomeAsync()).Obstacle?.Kind);
        Assert.Equal(3, (await team.ListSessionsAsync()).Count(session => session.Purpose == "Assign"));
    }

    [Fact]
    public async Task Pausing_stops_every_agent_until_the_founder_resumes()
    {
        var (team, building) = await StartBuildingAsync(new { startOfWork = "RightAway" });

        await team.PauseAsync(true);
        Assert.False((await SubmitAsync(team, building)).Accepted);
        await team.WaitForWorkerAsync();
        Assert.False(await team.ReportAsync(building, 1));
        Assert.DoesNotContain(await team.ListSessionsAsync(), session => session.State == "Active");

        await team.PauseAsync(false);
        Assert.Equal("Active", (await team.WaitForSessionAsync("Build", number: 2)).State);
    }

    [Fact]
    public async Task Work_goes_on_by_itself_once_somebody_picks_a_lead()
    {
        var team = await TestTeam.CreateAsync(platform, "Plan");
        await team.WaitForWorkerAsync();
        Assert.Equal("NoLead", (await team.GetOutcomeAsync()).Obstacle?.Kind);

        await team.PickLeadAsync(team.Agent);
        await CheckAsync(team);

        Assert.Equal("Active", (await team.WaitForSessionAsync("Plan")).State);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(10_001, null)]
    [InlineData(5, 4)]
    public async Task Rules_that_make_no_sense_are_refused(int spendingCap, int? leadMayRaiseCapTo)
    {
        var team = await TestTeam.CreateAsync(platform);

        var failure = await Assert.ThrowsAsync<HttpRequestException>(
            () => team.SetRulesAsync(new { spendingCap, leadMayRaiseCapTo }));

        Assert.Equal(HttpStatusCode.BadRequest, failure.StatusCode);
    }

    /// <summary>A lead that planned the work and gave the first task to a builder, whose session has started.</summary>
    private async Task<(TestTeam Team, SessionView Building)> StartBuildingAsync(
        object rules,
        int taskCount = 1)
    {
        var team = await TestTeam.CreateLedAsync(platform, rules, "Plan", "Assign");
        var (_, builder) = await team.AddAgentAsync("Submit");
        var planning = await team.WaitForSessionAsync("Plan");
        await team.ActAsync(planning, (lead, request) =>
            lead.PlanAsync(request, new([.. Enumerable.Repeat(new PlannedTask("Write the file", "The file opens in Excel"), taskCount)]), default));
        await team.EndSessionAsync(planning);
        await AssignAsync(team, (await team.ListTasksAsync())[0].Id, builder);
        var building = await team.WaitForSessionAsync("Build");
        await team.ActAsync(building, (agent, request) => agent.AcceptAssignmentAsync(request, default));
        return (team, building);
    }

    private static async Task AssignAsync(TestTeam team, Guid task, Guid agent, int number = 1)
    {
        var assigning = await team.WaitForSessionAsync("Assign", number);
        await team.ActAsync(assigning, (lead, request) => lead.AssignAsync(request, task, agent, default));
        await team.EndSessionAsync(assigning);
    }

    private static Task<ActionAnswer> SubmitAsync(TestTeam team, SessionView session) =>
        team.ActAsync(session, (agent, request) => agent.SubmitAsync(request, Commit, "Streams the file.", default));

    private static Task<HttpResponseMessage> RaiseAsync(TestTeam team, SessionView session, decimal cap) =>
        team.InterveneAsync("RaiseCap", session.TaskId, cap);

    private static async Task FallQuietAsync(TestTeam team, int number)
    {
        var session = await team.WaitForSessionAsync("Build", number);
        await team.UseAsync<WorkDbContext, int>(database => database.Sessions
            .Where(stored => stored.Id == session.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(
                stored => stored.LastActiveAt, DateTimeOffset.UtcNow - CheckOnWork.QuietAfter)));

        // The background worker finds it, within a few seconds.
        while ((await team.WaitForSessionAsync("Build", number)).State == "Active")
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Runs the periodic checks now instead of waiting for the background worker.</summary>
    private static Task<bool> CheckAsync(TestTeam team) =>
        team.UseAsync<IPeriodicCheck, bool>(async check =>
        {
            await check.RunAsync(default);
            return true;
        });
}
