using System.Net;
using AssemblyPlatform.Authority.Contracts;
using AssemblyPlatform.Data;
using AssemblyPlatform.Host;
using AssemblyPlatform.Work;
using AssemblyPlatform.Work.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>A lead splits an outcome into tasks, and Assembly refuses whatever the lead may not do.</summary>
public sealed class PlanningTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    private static readonly PlannedTask[] Tasks =
    [
        new("Add an export button", "The button is on the invoice page"),
        new("Write the file", "The file opens in Excel"),
    ];

    [Fact]
    public async Task A_lead_plans_an_outcome()
    {
        var team = await CreateTeamAsync("Plan");

        var answer = await PlanAsync(team, new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, Tasks);

        Assert.True(answer.Accepted, answer.Refusal);
        Assert.Equal(Tasks, await ListPlanAsync(team));
        Assert.Null(Assert.Single(await team.ListRequestsAsync()).Refusal);
    }

    [Fact]
    public async Task Repeating_a_plan_many_times_at_once_adds_its_tasks_once()
    {
        var team = await CreateTeamAsync("Plan");
        var request = new AgentRequest(Guid.NewGuid(), team.Agent);

        var answers = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => PlanAsync(team, request, team.Outcome, Tasks)));

        Assert.All(answers, answer => Assert.True(answer.Accepted, answer.Refusal));
        Assert.Equal(Tasks, await ListPlanAsync(team));
        Assert.Single(await team.ListRequestsAsync());
    }

    [Fact]
    public async Task Two_different_plans_at_once_leave_only_one()
    {
        var team = await CreateTeamAsync("Plan");

        var answers = await Task.WhenAll(Tasks.Select(task =>
            PlanAsync(team, new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, task)));

        Assert.Single(answers, answer => answer.Accepted);
        Assert.Single(await ListPlanAsync(team));
    }

    [Fact]
    public async Task A_role_without_the_permission_is_refused_and_the_attempt_is_kept()
    {
        var team = await CreateTeamAsync("Submit", "ApproveReview");

        var answer = await PlanAsync(team, new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, Tasks);

        Assert.Equal("This role does not have the permission Plan.", answer.Refusal);
        Assert.Empty(await ListPlanAsync(team));
        var attempt = Assert.Single(await team.ListRequestsAsync());
        Assert.Equal((team.Agent, "Plan", answer.Refusal), (attempt.AgentId, attempt.Action, attempt.Refusal));
    }

    [Fact]
    public async Task A_permission_that_was_taken_away_no_longer_counts()
    {
        var team = await CreateTeamAsync("Plan");
        await team.SetPermissionsAsync(team.Role);

        var answer = await PlanAsync(team, new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, Tasks);

        Assert.False(answer.Accepted);
    }

    [Fact]
    public async Task An_agent_cannot_plan_for_another_organization()
    {
        var team = await CreateTeamAsync("Plan");
        var otherTeam = await CreateTeamAsync("Plan");

        var answer = await PlanAsync(team, new AgentRequest(Guid.NewGuid(), team.Agent), otherTeam.Outcome, Tasks);

        Assert.Equal("There is no such outcome.", answer.Refusal);
        Assert.Empty(await ListPlanAsync(otherTeam));
        Assert.Empty(await otherTeam.ListRequestsAsync());
    }

    [Fact]
    public async Task Reusing_a_request_id_for_another_plan_is_refused()
    {
        var team = await CreateTeamAsync("Plan");
        var request = new AgentRequest(Guid.NewGuid(), team.Agent);
        await PlanAsync(team, request, team.Outcome, Tasks);

        var answer = await PlanAsync(team, request, team.Outcome, Tasks[0]);

        Assert.Equal("This request id was already used for something else.", answer.Refusal);
        Assert.Equal(Tasks, await ListPlanAsync(team));
    }

    [Fact]
    public async Task One_request_id_used_for_two_outcomes_at_once_plans_only_one()
    {
        var team = await CreateTeamAsync("Plan");
        var request = new AgentRequest(Guid.NewGuid(), team.Agent);

        var answers = await Task.WhenAll(
            PlanAsync(team, request, team.Outcome, Tasks),
            PlanAsync(team, request, Guid.NewGuid(), Tasks));

        Assert.Single(answers, answer => answer.Refusal == "This request id was already used for something else.");
    }

    [Fact]
    public async Task Saving_the_same_permissions_never_refuses_an_agent_at_work()
    {
        var team = await CreateTeamAsync("Plan");
        using var finished = new CancellationTokenSource();
        var saving = SaveRepeatedlyAsync();

        for (var attempt = 0; attempt < 100; attempt++)
        {
            // The outcome does not exist, so the only way to get another refusal is to lose the permission.
            var answer = await PlanAsync(team, new AgentRequest(Guid.NewGuid(), team.Agent), Guid.NewGuid(), Tasks);
            Assert.Equal("There is no such outcome.", answer.Refusal);
        }

        await finished.CancelAsync();
        await saving;

        async Task SaveRepeatedlyAsync()
        {
            while (!finished.IsCancellationRequested)
            {
                await team.SetPermissionsAsync(team.Role, "Plan");
            }
        }
    }

    [Fact]
    public async Task Taking_a_permission_away_waits_for_the_change_it_allowed()
    {
        var team = await CreateTeamAsync("Plan");
        await using var scope = await platform.Services.GetRequiredService<PlatformShell>().BeginScopeAsync(default);
        var permissions = scope.ServiceProvider.GetRequiredService<IRolePermissions>();
        Task<HttpResponseMessage>? takingAway = null;

        await scope.ServiceProvider.GetRequiredService<DatabaseTransaction>().RunAsync(
            async () =>
            {
                Assert.True(await permissions.AllowAsync(team.Role, Permission.Plan, default));
                takingAway = team.SetPermissionsAsync(team.Role);
                await Task.Delay(300, TestContext.Current.CancellationToken);
                Assert.False(takingAway.IsCompleted);
                return true;
            },
            default);

        Assert.Equal(HttpStatusCode.NoContent, (await takingAway!).StatusCode);
    }

    [Theory]
    [InlineData("99")]
    [InlineData("Everything")]
    public async Task An_unknown_permission_is_refused(string permission)
    {
        var team = await CreateTeamAsync("Plan");

        var response = await team.SetPermissionsAsync(team.Role, permission);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(0, "The file opens")]
    [InlineData(21, "The file opens")]
    [InlineData(1, " ")]
    [InlineData(1, "The file\0opens")]
    public async Task An_unusable_plan_is_refused_and_can_be_corrected(int count, string check)
    {
        var team = await CreateTeamAsync("Plan");
        var unusable = Enumerable.Repeat(new PlannedTask("Write the file", check), count).ToArray();

        var refused = await PlanAsync(team, new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, unusable);
        var corrected = await PlanAsync(team, new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, Tasks);

        Assert.False(refused.Accepted);
        Assert.True(corrected.Accepted, corrected.Refusal);
    }

    [Fact]
    public async Task A_request_that_is_too_large_is_refused_and_not_kept()
    {
        var team = await CreateTeamAsync("Plan");
        var huge = new PlannedTask("Write the file", new string('a', 300_000));

        var answer = await PlanAsync(team, new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, huge);

        Assert.Equal("This request is too large.", answer.Refusal);
        Assert.Empty(await team.ListRequestsAsync());
    }

    [Fact]
    public async Task Permissions_cannot_be_set_through_another_organization()
    {
        var team = await CreateTeamAsync("Plan");
        var otherTeam = await CreateTeamAsync("Plan");

        var response = await otherTeam.SetPermissionsAsync(team.Role, "ApproveReview");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private Task<TestTeam> CreateTeamAsync(params string[] permissions) =>
        TestTeam.CreateAsync(platform, permissions);

    private static Task<ActionAnswer> PlanAsync(
        TestTeam team,
        AgentRequest request,
        Guid outcome,
        params PlannedTask[] tasks) =>
        team.ActAsync(actions => actions.PlanAsync(request, outcome, new(tasks), default));

    private static async Task<IEnumerable<PlannedTask>> ListPlanAsync(TestTeam team) =>
        (await team.ListTasksAsync()).Select(task => new PlannedTask(task.Title, task.Check));
}
