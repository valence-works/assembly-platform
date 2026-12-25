using System.Net;
using System.Net.Http.Json;
using AssemblyPlatform.Authority.Contracts;
using AssemblyPlatform.Data;
using AssemblyPlatform.Host;
using AssemblyPlatform.Work.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>A lead splits an outcome into tasks, and Assembly refuses whatever the lead may not do.</summary>
public sealed class PlanningTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    private static readonly TimeSpan WorkerDeadline = TimeSpan.FromSeconds(15);

    private static readonly PlannedTask[] Tasks =
    [
        new("Add an export button", "The button is on the invoice page"),
        new("Write the file", "The file opens in Excel"),
    ];

    private readonly HttpClient client = platform.CreateClient();

    [Fact]
    public async Task A_lead_plans_an_outcome()
    {
        var team = await CreateTeamAsync("Plan");

        var answer = await PlanAsync(new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, Tasks);

        Assert.True(answer.Accepted, answer.Refusal);
        Assert.Equal(Tasks, await ListTasksAsync(team));
        Assert.Null(Assert.Single(await ListRequestsAsync(team)).Refusal);
    }

    [Fact]
    public async Task Repeating_a_plan_many_times_at_once_adds_its_tasks_once()
    {
        var team = await CreateTeamAsync("Plan");
        var request = new AgentRequest(Guid.NewGuid(), team.Agent);

        var answers = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => PlanAsync(request, team.Outcome, Tasks)));

        Assert.All(answers, answer => Assert.True(answer.Accepted, answer.Refusal));
        Assert.Equal(Tasks, await ListTasksAsync(team));
        Assert.Single(await ListRequestsAsync(team));
    }

    [Fact]
    public async Task Two_different_plans_at_once_leave_only_one()
    {
        var team = await CreateTeamAsync("Plan");

        var answers = await Task.WhenAll(Tasks.Select(task =>
            PlanAsync(new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, task)));

        Assert.Single(answers, answer => answer.Accepted);
        Assert.Single(await ListTasksAsync(team));
    }

    [Fact]
    public async Task A_role_without_the_permission_is_refused_and_the_attempt_is_kept()
    {
        var team = await CreateTeamAsync("Submit", "ApproveReview");

        var answer = await PlanAsync(new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, Tasks);

        Assert.Equal("This role does not have the permission Plan.", answer.Refusal);
        Assert.Empty(await ListTasksAsync(team));
        var attempt = Assert.Single(await ListRequestsAsync(team));
        Assert.Equal((team.Agent, "Plan", answer.Refusal), (attempt.AgentId, attempt.Action, attempt.Refusal));
    }

    [Fact]
    public async Task A_permission_that_was_taken_away_no_longer_counts()
    {
        var team = await CreateTeamAsync("Plan");
        await SetPermissionsAsync(team.Organization, team.Role);

        var answer = await PlanAsync(new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, Tasks);

        Assert.False(answer.Accepted);
    }

    [Fact]
    public async Task An_agent_cannot_plan_for_another_organization()
    {
        var team = await CreateTeamAsync("Plan");
        var otherTeam = await CreateTeamAsync("Plan");

        var answer = await PlanAsync(new AgentRequest(Guid.NewGuid(), team.Agent), otherTeam.Outcome, Tasks);

        Assert.Equal("There is no such outcome.", answer.Refusal);
        Assert.Empty(await ListTasksAsync(otherTeam));
        Assert.Empty(await ListRequestsAsync(otherTeam));
    }

    [Fact]
    public async Task Reusing_a_request_id_for_another_plan_is_refused()
    {
        var team = await CreateTeamAsync("Plan");
        var request = new AgentRequest(Guid.NewGuid(), team.Agent);
        await PlanAsync(request, team.Outcome, Tasks);

        var answer = await PlanAsync(request, team.Outcome, Tasks[0]);

        Assert.Equal("This request id was already used for something else.", answer.Refusal);
        Assert.Equal(Tasks, await ListTasksAsync(team));
    }

    [Fact]
    public async Task One_request_id_used_for_two_outcomes_at_once_plans_only_one()
    {
        var team = await CreateTeamAsync("Plan");
        var request = new AgentRequest(Guid.NewGuid(), team.Agent);

        var answers = await Task.WhenAll(
            PlanAsync(request, team.Outcome, Tasks),
            PlanAsync(request, Guid.NewGuid(), Tasks));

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
            var answer = await PlanAsync(new AgentRequest(Guid.NewGuid(), team.Agent), Guid.NewGuid(), Tasks);
            Assert.Equal("There is no such outcome.", answer.Refusal);
        }

        await finished.CancelAsync();
        await saving;

        async Task SaveRepeatedlyAsync()
        {
            while (!finished.IsCancellationRequested)
            {
                await SetPermissionsAsync(team.Organization, team.Role, "Plan");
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
                takingAway = SetPermissionsAsync(team.Organization, team.Role);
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

        var response = await SetPermissionsAsync(team.Organization, team.Role, permission);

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

        var refused = await PlanAsync(new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, unusable);
        var corrected = await PlanAsync(new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, Tasks);

        Assert.False(refused.Accepted);
        Assert.True(corrected.Accepted, corrected.Refusal);
    }

    [Fact]
    public async Task Permissions_cannot_be_set_through_another_organization()
    {
        var team = await CreateTeamAsync("Plan");
        var otherTeam = await CreateTeamAsync("Plan");

        var response = await SetPermissionsAsync(otherTeam.Organization, team.Role, "ApproveReview");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<ActionAnswer> PlanAsync(AgentRequest request, Guid outcome, params PlannedTask[] tasks)
    {
        await using var scope = await platform.Services.GetRequiredService<PlatformShell>().BeginScopeAsync(default);
        return await scope.ServiceProvider.GetRequiredService<ITeamActions>()
            .PlanAsync(request, outcome, tasks, default);
    }

    /// <summary>One agent in a role with these permissions, and an outcome that waits for a plan.</summary>
    private async Task<Team> CreateTeamAsync(params string[] permissions)
    {
        var team = new Team(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var root = $"api/organizations/{team.Organization}";
        await PutAsync(root, new { name = "Harbor" });
        await PutAsync($"{root}/roles/{team.Role}", new { name = "Lead", instructions = "Plan the work." });
        await PutAsync($"{root}/agents/{team.Agent}", new { name = "Ada", roleId = team.Role });
        await PutAsync($"{root}/outcomes/{team.Outcome}", new { statement = "Customers can export invoices" });
        (await SetPermissionsAsync(team.Organization, team.Role, permissions)).EnsureSuccessStatusCode();
        await WaitUntilOutcomeWaitsForPlanAsync(root);
        return team;
    }

    private async Task WaitUntilOutcomeWaitsForPlanAsync(string root)
    {
        var deadline = DateTime.UtcNow + WorkerDeadline;
        while (Assert.Single(await GetAsync<OutcomeView>($"{root}/outcomes")).State != "WaitingForPlan")
        {
            Assert.True(DateTime.UtcNow < deadline, "The worker did not pick up the outcome.");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }

    private Task<HttpResponseMessage> SetPermissionsAsync(Guid organization, Guid role, params string[] permissions) =>
        client.PutAsJsonAsync($"api/organizations/{organization}/roles/{role}/permissions", new { permissions });

    private async Task PutAsync(string path, object body) =>
        (await client.PutAsJsonAsync(path, body)).EnsureSuccessStatusCode();

    private Task<List<PlannedTask>> ListTasksAsync(Team team) =>
        GetAsync<PlannedTask>($"api/organizations/{team.Organization}/outcomes/{team.Outcome}/tasks");

    private Task<List<RequestView>> ListRequestsAsync(Team team) =>
        GetAsync<RequestView>($"api/organizations/{team.Organization}/outcomes/{team.Outcome}/agent-requests");

    private async Task<List<T>> GetAsync<T>(string path) => (await client.GetFromJsonAsync<List<T>>(path))!;

    private sealed record Team(Guid Organization, Guid Role, Guid Agent, Guid Outcome);

    private sealed record OutcomeView(string State);

    private sealed record RequestView(Guid AgentId, string Action, string? Refusal);
}
