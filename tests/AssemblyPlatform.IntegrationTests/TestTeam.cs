using System.Net.Http.Json;
using AssemblyPlatform.Host;
using AssemblyPlatform.Work.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>An organization with one agent, its role, and an outcome that waits for a plan.</summary>
internal sealed class TestTeam
{
    private static readonly TimeSpan WorkerDeadline = TimeSpan.FromSeconds(15);

    private readonly PlatformFixture platform;
    private readonly HttpClient client;

    private TestTeam(PlatformFixture platform)
    {
        this.platform = platform;
        client = platform.CreateClient();
    }

    public Guid Organization { get; } = Guid.NewGuid();
    public Guid Outcome { get; } = Guid.NewGuid();
    public Guid Role { get; private set; }
    public Guid Agent { get; private set; }

    private string Root => $"api/organizations/{Organization}";

    /// <param name="platform">The running application.</param>
    /// <param name="permissions">What the role of <see cref="Agent"/> may do.</param>
    public static Task<TestTeam> CreateAsync(PlatformFixture platform, params string[] permissions) =>
        CreateAsync(platform, permissions, rules: null);

    public static async Task<TestTeam> CreateAsync(PlatformFixture platform, string[] permissions, object? rules)
    {
        var team = new TestTeam(platform);
        await team.PutAsync(team.Root, new { name = "Harbor" });
        if (rules is not null)
        {
            await team.SetRulesAsync(rules);
        }

        (team.Role, team.Agent) = await team.AddAgentAsync(permissions);
        await team.PutAsync($"{team.Root}/outcomes/{team.Outcome}", new { projectId = team.Organization, statement = "Customers can export invoices" });
        await team.WaitUntilOutcomeWaitsForPlanAsync();
        return team;
    }

    /// <summary>Adds an agent in a new role of its own. The organization's first team shares its id.</summary>
    public Task<(Guid Role, Guid Agent)> AddAgentAsync(params string[] permissions) =>
        AddAgentToAsync(Organization, permissions);

    public async Task<Guid> AddTeamAsync()
    {
        var team = Guid.NewGuid();
        await PutAsync($"{Root}/teams/{team}", new { name = "Second team" });
        return team;
    }

    public async Task<(Guid Role, Guid Agent)> AddAgentToAsync(Guid team, params string[] permissions)
    {
        var role = Guid.NewGuid();
        var agent = Guid.NewGuid();
        await PutAsync($"{Root}/roles/{role}", new { name = "Role", instructions = "Do the work.", teamId = team });
        await PutAsync($"{Root}/agents/{agent}", new { name = "Ada", roleId = role });
        (await SetPermissionsAsync(role, permissions)).EnsureSuccessStatusCode();
        return (role, agent);
    }

    public Task<HttpResponseMessage> SetPermissionsAsync(Guid role, params string[] permissions) =>
        client.PutAsJsonAsync($"{Root}/roles/{role}/permissions", new { permissions });

    public Task SetRulesAsync(object rules) => PutAsync($"{Root}/rules", new { rules });

    /// <summary>Unless told otherwise, an answer to a plan is about the newest one.</summary>
    public async Task<HttpResponseMessage> DecideAsync(
        Guid id,
        string kind,
        string? words = null,
        string? commit = null,
        int? planNumber = null)
    {
        planNumber ??= (await GetOutcomeAsync()).PlanNumber;
        return await client.PutAsJsonAsync(
            $"{Root}/outcomes/{Outcome}/decisions/{id}",
            new { kind, words, planNumber, commit });
    }

    public Task<HttpResponseMessage> WriteNoteAsync(Guid id, string text) =>
        client.PutAsJsonAsync($"{Root}/projects/{Organization}/notes/{id}", new { text });

    public Task<HttpResponseMessage> AnswerAsync(Guid question, string answer) =>
        client.PutAsJsonAsync($"{Root}/outcomes/{Outcome}/questions/{question}/answer", new { answer });

    public Task<List<QuestionView>> ListQuestionsAsync() =>
        GetAsync<QuestionView>($"{Root}/outcomes/{Outcome}/questions");

    public Task<List<HistoryView>> ListHistoryAsync() =>
        GetAsync<HistoryView>($"{Root}/outcomes/{Outcome}/history");

    public Task<List<HistoryView>> ListConversationAsync() =>
        GetAsync<HistoryView>($"{Root}/projects/{Organization}/conversation");

    /// <summary>Does what an agent would do, in a scope of its own like a separate request.</summary>
    public async Task<ActionAnswer> ActAsync(Func<ITeamActions, Task<ActionAnswer>> action)
    {
        await using var scope = await platform.Services.GetRequiredService<PlatformShell>().BeginScopeAsync(default);
        return await action(scope.ServiceProvider.GetRequiredService<ITeamActions>());
    }

    /// <summary>Lets <see cref="Agent"/> plan the outcome as a single task, which the founder approves.</summary>
    public async Task<Guid> StartOneTaskAsync()
    {
        var answer = await ActAsync(lead => lead.PlanAsync(
            new AgentRequest(Guid.NewGuid(), Agent),
            Outcome,
            [new PlannedTask("Write the file", "The file opens in Excel")],
            default));
        Assert.True(answer.Accepted, answer.Refusal);
        (await DecideAsync(Guid.NewGuid(), "ApprovePlan")).EnsureSuccessStatusCode();
        return Assert.Single(await ListTasksAsync()).Id;
    }

    public Task<List<SubmissionView>> ListSubmissionsAsync(Guid task) =>
        GetAsync<SubmissionView>($"{Root}/outcomes/{Outcome}/tasks/{task}/submissions");

    public async Task<OutcomeView> GetOutcomeAsync() =>
        Assert.Single(await GetAsync<OutcomeView>($"{Root}/outcomes"));

    public Task<List<DecisionView>> ListDecisionsAsync() =>
        GetAsync<DecisionView>($"{Root}/outcomes/{Outcome}/decisions");

    public Task<List<TaskView>> ListTasksAsync() => GetAsync<TaskView>($"{Root}/outcomes/{Outcome}/tasks");

    public Task<List<RequestView>> ListRequestsAsync() =>
        GetAsync<RequestView>($"{Root}/outcomes/{Outcome}/agent-requests");

    private async Task WaitUntilOutcomeWaitsForPlanAsync()
    {
        var deadline = DateTime.UtcNow + WorkerDeadline;
        while ((await GetOutcomeAsync()).State != "WaitingForPlan")
        {
            Assert.True(DateTime.UtcNow < deadline, "The worker did not pick up the outcome.");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }

    private async Task PutAsync(string path, object body) =>
        (await client.PutAsJsonAsync(path, body)).EnsureSuccessStatusCode();

    private async Task<List<T>> GetAsync<T>(string path) => (await client.GetFromJsonAsync<List<T>>(path))!;
}

internal sealed record OutcomeView(string State, int PlanNumber, string? ResultCommit);

internal sealed record DecisionView(string Kind, string? Words, string? Commit);

internal sealed record QuestionView(Guid Id, Guid AgentId, string Text, string? Answer);

internal sealed record HistoryView(string Kind, Guid? AgentId, string? Text);

internal sealed record TaskView(Guid Id, string Title, string Check, AssignmentView? Assignment);

internal sealed record AssignmentView(Guid AgentId, string State);

internal sealed record RequestView(Guid AgentId, string Action, string? Refusal);

internal sealed record SubmissionView(
    int Number,
    string Commit,
    string State,
    ApprovalView? Approval,
    List<FindingView> Findings);

internal sealed record ApprovalView(Guid AgentId, string Text);

internal sealed record FindingView(Guid AgentId, string Text);
