using System.Net;
using AssemblyPlatform.Work;
using AssemblyPlatform.Work.Contracts;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>Which repository an outcome changes, and which other outcome it waits for.</summary>
public sealed class PlacementTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    private static readonly string Commit = new('a', 40);
    private static readonly PlannedTask[] OneTask = [new("Write the file", "The file opens in Excel")];

    [Fact]
    public async Task A_plan_names_the_repository_when_there_are_several()
    {
        var team = await TestTeam.CreateAsync(platform, "Plan");
        var second = await team.AddRepositoryAsync();
        var elsewhere = await (await TestTeam.CreateAsync(platform)).AddRepositoryAsync();

        var unnamed = await PlanAsync(team, new(OneTask));
        var foreign = await PlanAsync(team, new(OneTask, elsewhere));
        var named = await PlanAsync(team, new(OneTask, second));

        Assert.Equal("Name one of the repositories of this project.", unnamed.Refusal);
        Assert.Equal("Name one of the repositories of this project.", foreign.Refusal);
        Assert.True(named.Accepted, named.Refusal);
        Assert.Equal(second, (await team.GetOutcomeAsync()).RepositoryId);
    }

    [Fact]
    public async Task An_outcome_starts_once_the_one_it_waits_for_is_merged()
    {
        var team = await CreateLedTeamAsync();
        var second = await team.StateAnotherOutcomeAsync();
        await PlanAsync(second, new(OneTask, WaitFor: new(team.Outcome, "Both change the export page.")));
        await second.EndSessionAsync(await second.WaitForSessionAsync("Plan"));
        await second.WaitForWorkerAsync();
        Assert.DoesNotContain(await second.ListSessionsAsync(), session => session.Purpose == "Assign");
        Assert.Equal(
            new WaitView(team.Outcome, "Both change the export page."), (await second.GetOutcomeAsync()).Wait);

        await FinishAsync(team);
        await team.WaitForWorkerAsync();
        await second.WaitForWorkerAsync();
        Assert.DoesNotContain(await second.ListSessionsAsync(), session => session.Purpose == "Assign");
        await team.UseAsync<IDeliveries, bool>(async deliveries =>
        {
            await deliveries.RecordAsync(
                team.Outcome, new Delivery("result", Commit, null, null, DeliveryState.Merged, null), default);
            return true;
        });

        await second.WaitForSessionAsync("Assign");
        Assert.Null((await second.GetOutcomeAsync()).Wait);
    }

    [Fact]
    public async Task The_founder_can_let_work_start_that_waits_in_vain()
    {
        var team = await CreateLedTeamAsync();
        var second = await team.StateAnotherOutcomeAsync();
        await PlanAsync(second, new(OneTask, WaitFor: new(team.Outcome, "Both change the export page.")));
        await second.EndSessionAsync(await second.WaitForSessionAsync("Plan"));
        await team.DecideAsync(Guid.NewGuid(), "Reject");
        await team.WaitForWorkerAsync();
        await second.WaitForWorkerAsync();
        Assert.Equal("WaitsInVain", (await second.GetOutcomeAsync()).Obstacle?.Kind);

        await second.InterveneAsync("StopWaiting");

        await second.WaitForSessionAsync("Assign");
    }

    [Fact]
    public async Task Outcomes_cannot_wait_for_each_other()
    {
        var team = await CreateLedTeamAsync();
        var second = await team.StateAnotherOutcomeAsync();
        await PlanAsync(second, new(OneTask, WaitFor: new(team.Outcome, "Same page.")));

        var circle = await PlanAsync(team, new(OneTask, WaitFor: new(second.Outcome, "Same page.")));
        var itself = await PlanAsync(team, new(OneTask, WaitFor: new(team.Outcome, "Same page.")));
        var unknown = await PlanAsync(team, new(OneTask, WaitFor: new(Guid.NewGuid(), "Same page.")));

        Assert.Equal("These outcomes would wait for each other.", circle.Refusal);
        Assert.Equal("These outcomes would wait for each other.", itself.Refusal);
        Assert.Equal("There is no such outcome to wait for.", unknown.Refusal);
        Assert.Equal("WaitingForPlan", (await team.GetOutcomeAsync()).State);
    }

    [Fact]
    public async Task Changes_stay_in_the_repository_of_the_finished_tasks()
    {
        var team = await CreateLedTeamAsync();
        var first = await team.AddRepositoryAsync();
        var second = await team.AddRepositoryAsync();
        await PlanAsync(team, new(OneTask, first));
        await team.FinishOnlyTaskAsync(Commit);
        await team.DecideAsync(Guid.NewGuid(), "AskForChanges", "Show progress.", Commit);

        var moved = await PlanAsync(team, new(OneTask, second));
        var stayed = await PlanAsync(team, new(OneTask, first));

        Assert.Equal("The finished tasks of this outcome are in another repository.", moved.Refusal);
        Assert.True(stayed.Accepted, stayed.Refusal);
    }

    [Theory]
    [InlineData("http://git.example/harbor")]
    [InlineData("https://user:secret@git.example/harbor")]
    [InlineData("https://git.example/harbor?token=secret")]
    [InlineData("ext::sh -c touch% /tmp/x")]
    [InlineData("c:/harbor")]
    [InlineData("file:c:/harbor")]
    [InlineData("https://git.example/harbor\nnext")]
    [InlineData("--upload-pack=touch")]
    public async Task An_address_that_could_run_something_or_leak_a_secret_is_refused(string url)
    {
        var team = await TestTeam.CreateAsync(platform);

        var failure = await Assert.ThrowsAsync<HttpRequestException>(() => team.AddRepositoryAsync(url));

        Assert.Equal(HttpStatusCode.BadRequest, failure.StatusCode);
    }

    private Task<TestTeam> CreateLedTeamAsync() =>
        TestTeam.CreateLedAsync(platform, new { startOfWork = "RightAway" }, "Plan", "Assign");

    private static Task<ActionAnswer> PlanAsync(TestTeam team, OutcomePlan plan) =>
        team.ActAsync(actions =>
            actions.PlanAsync(new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, plan, default));

    private static async Task FinishAsync(TestTeam team)
    {
        await PlanAsync(team, new(OneTask));
        await team.FinishOnlyTaskAsync(Commit);
        (await team.DecideAsync(Guid.NewGuid(), "Accept", commit: Commit)).EnsureSuccessStatusCode();
    }
}
