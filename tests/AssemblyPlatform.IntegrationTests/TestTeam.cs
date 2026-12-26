using System.Net.Http.Json;
using AssemblyPlatform.Data.Queue;
using AssemblyPlatform.Host;
using AssemblyPlatform.Organizations.Contracts;
using AssemblyPlatform.Work;
using AssemblyPlatform.Work.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>An organization with one agent, its role, and an outcome that waits for a plan.</summary>
internal sealed class TestTeam
{
    private static readonly TimeSpan WorkerDeadline = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan AgentDeadline = TimeSpan.FromSeconds(90);

    private readonly HttpClient client;

    /// <summary>Null when the application is a program of its own, which a test cannot look inside.</summary>
    private readonly PlatformFixture? platform;

    private TestTeam(PlatformFixture platform)
        : this(platform.CreateFounder()) => this.platform = platform;

    private TestTeam(HttpClient founder) => client = founder;

    public Guid Organization { get; private init; } = Guid.NewGuid();
    public Guid Outcome { get; private init; } = Guid.NewGuid();
    public Guid Role { get; private set; }
    public Guid Agent { get; private set; }

    private string Root => $"api/organizations/{Organization}";

    /// <param name="platform">The running application.</param>
    /// <param name="permissions">What the role of <see cref="Agent"/> may do.</param>
    public static Task<TestTeam> CreateAsync(PlatformFixture platform, params string[] permissions) =>
        CreateAsync(platform, permissions, rules: null);

    public static async Task<TestTeam> CreateAsync(
        PlatformFixture platform,
        string[] permissions,
        object? rules,
        string? repositoryUrl = null)
    {
        var team = await CreateOrganizationAsync(platform, permissions, rules, repositoryUrl);
        await team.StateOutcomeAsync();
        return team;
    }

    /// <summary>As above, with <see cref="Agent"/> as the lead that Assembly puts to work.</summary>
    public static async Task<TestTeam> CreateLedAsync(
        PlatformFixture platform,
        object? rules,
        params string[] permissions)
    {
        var team = await CreateOrganizationAsync(platform, permissions, rules);
        await team.PickLeadAsync(team.Agent);
        await team.StateOutcomeAsync();
        return team;
    }

    /// <summary>
    /// A lead, a builder and a reviewer that are separate programs and work by themselves, on a real repository.
    /// </summary>
    /// <param name="platform">The running application.</param>
    /// <param name="builderProgram">How the builder behaves, by the name of its program.</param>
    /// <param name="rules">The founder's rules.</param>
    public static async Task<TestTeam> CreateRunningAsync(AgentFixture platform, string builderProgram, object rules)
    {
        var team = new TestTeam(platform);
        await team.StartWorkingAsync(await platform.CreateRepositoryAsync(), rules, builderProgram);
        return team;
    }

    /// <summary>As above, on an application that is a program of its own.</summary>
    public static async Task<TestTeam> CreateRunningAsync(
        HttpClient founder,
        string repositoryUrl,
        object rules,
        params string[] builderPrograms)
    {
        var team = new TestTeam(founder);
        await team.StartWorkingAsync(repositoryUrl, rules, builderPrograms);
        return team;
    }

    private async Task StartWorkingAsync(string repositoryUrl, object rules, params string[] builderPrograms)
    {
        await PutAsync(Root, new { name = "Harbor" });
        await SetRulesAsync(rules);
        await AddRepositoryAsync(repositoryUrl);
        (Role, Agent) = await AddAgentToAsync(Organization, ["Plan", "Assign"], "Lead");
        foreach (var program in builderPrograms)
        {
            // May approve, but not report findings, so a builder never gets a review to do.
            var (_, builder) = await AddAgentToAsync(Organization, ["Submit", "ApproveReview"], "Builder");
            await PickProgramAsync(builder, program);
        }

        await AddAgentToAsync(Organization, ["ReportFinding", "ApproveReview"], "Reviewer");
        await PickLeadAsync(Agent);
        await StateOutcomeAsync();
    }

    private static async Task<TestTeam> CreateOrganizationAsync(
        PlatformFixture platform,
        string[] permissions,
        object? rules,
        string? repositoryUrl = null)
    {
        var team = new TestTeam(platform);
        await team.PutAsync(team.Root, new { name = "Harbor" });
        if (rules is not null)
        {
            await team.SetRulesAsync(rules);
        }

        await team.AddRepositoryAsync(repositoryUrl);
        (team.Role, team.Agent) = await team.AddAgentAsync(permissions);
        return team;
    }

    private async Task StateOutcomeAsync()
    {
        await PutAsync(
            $"{Root}/outcomes/{Outcome}",
            new { projectId = Organization, statement = "Customers can export invoices" });
        await WaitUntilOutcomeWaitsForPlanAsync();
    }

    /// <summary>The same team, looking at another outcome of the same project.</summary>
    public async Task<TestTeam> StateAnotherOutcomeAsync()
    {
        var team = new TestTeam(platform!) { Organization = Organization, Role = Role, Agent = Agent };
        await team.StateOutcomeAsync();
        return team;
    }

    public async Task<Guid> AddRepositoryAsync(string? url = null)
    {
        var id = Guid.NewGuid();
        await PutAsync(
            $"{Root}/repositories/{id}",
            new { projectId = Organization, url = url ?? $"file:///no-such-folder/{id:N}" });
        return id;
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

    public async Task<(Guid Role, Guid Agent)> AddAgentToAsync(
        Guid team,
        string[] permissions,
        string roleName = "Role")
    {
        var role = Guid.NewGuid();
        var agent = Guid.NewGuid();
        await PutAsync($"{Root}/roles/{role}", new { name = roleName, instructions = "Do the work.", teamId = team });
        await PutAsync($"{Root}/agents/{agent}", new { name = "Ada", roleId = role });
        (await SetPermissionsAsync(role, permissions)).EnsureSuccessStatusCode();
        return (role, agent);
    }

    public async Task<List<Guid>> ListAgentsOnAsync(string program) =>
        (await GetAsync<AgentView>($"{Root}/agents")).FindAll(agent => agent.Program == program).ConvertAll(agent => agent.Id);

    public Task PickProgramAsync(Guid agent, string? program) =>
        PutAsync($"{Root}/agents/{agent}/program", new { program });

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
        return await PutDecisionAsync(
            id,
            new { kind, words, planNumber, commit, taskId = (Guid?)null, cap = (decimal?)null });
    }

    /// <summary>Accepts whatever result is there.</summary>
    public async Task<HttpResponseMessage> AcceptAsync() =>
        await DecideAsync(Guid.NewGuid(), "Accept", commit: (await GetOutcomeAsync()).ResultCommit);

    /// <summary>Asks for changes to whatever result is there.</summary>
    public async Task<HttpResponseMessage> AskForChangesAsync(string words) =>
        await DecideAsync(Guid.NewGuid(), "AskForChanges", words, (await GetOutcomeAsync()).ResultCommit);

    /// <summary>Changes how work goes that is already under way.</summary>
    public Task<HttpResponseMessage> InterveneAsync(string kind, Guid? taskId = null, decimal? cap = null) =>
        PutDecisionAsync(
            Guid.NewGuid(),
            new { kind, words = (string?)null, planNumber = (int?)null, commit = (string?)null, taskId, cap });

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

    /// <summary>Gives the only repository another address.</summary>
    public async Task MoveRepositoryAsync(string url) =>
        await PutAsync($"{Root}/repositories/{Assert.Single(await ListRepositoriesAsync()).Id}/url", new { url });

    /// <param name="agent">Leads the organization's first team, which shares its id.</param>
    public Task PickLeadAsync(Guid agent) => PutAsync($"{Root}/teams/{Organization}/lead", new { agentId = agent });

    public Task<List<SessionView>> ListSessionsAsync() =>
        GetAsync<SessionView>($"{Root}/outcomes/{Outcome}/sessions");

    /// <summary>Waits until the worker has put an agent to work, and returns its session.</summary>
    public async Task<SessionView> WaitForSessionAsync(string purpose, int number = 1, int seconds = 15)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(seconds);
        while (true)
        {
            var sessions = (await ListSessionsAsync()).FindAll(session => session.Purpose == purpose);
            if (sessions.Count >= number)
            {
                return sessions[number - 1];
            }

            Assert.True(DateTime.UtcNow < deadline, $"There is no session {number} to {purpose}.");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }

    public async Task WaitForEndAsync(SessionView session)
    {
        var deadline = DateTime.UtcNow + WorkerDeadline;
        while ((await ListSessionsAsync()).Single(other => other.Id == session.Id).State == "Active")
        {
            Assert.True(DateTime.UtcNow < deadline, "The session did not end.");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Waits for agents that work by themselves, which takes longer than the worker alone.</summary>
    public async Task<OutcomeView> WaitForOutcomeAsync(Predicate<OutcomeView> isReached)
    {
        var deadline = DateTime.UtcNow + AgentDeadline;
        while (true)
        {
            var outcome = await GetOutcomeAsync();
            if (isReached(outcome))
            {
                return outcome;
            }

            var isStuck = outcome.Obstacle is not null || DateTime.UtcNow > deadline;
            Assert.False(isStuck, await DescribeSessionsAsync());
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }

    private async Task<string> DescribeSessionsAsync() =>
        "The agents did not get there. " + string.Join('\n', await ListSessionsAsync());

    /// <summary>Lets the worker finish everything it was asked to do.</summary>
    public async Task WaitForWorkerAsync()
    {
        var deadline = DateTime.UtcNow + WorkerDeadline;
        while (await UseAsync<QueueDbContext, bool>(queue => queue.Items.AnyAsync(item => item.SubjectId == Outcome)))
        {
            Assert.True(DateTime.UtcNow < deadline, "The worker did not finish.");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Does what an agent would do, in a scope of its own like a separate request.</summary>
    public Task<ActionAnswer> ActAsync(Func<TeamActions, Task<ActionAnswer>> action) => UseAsync(action);

    /// <summary>Does what an agent would do from its session.</summary>
    public Task<ActionAnswer> ActAsync(SessionView session, Func<ISessionActions, SessionRequest, Task<ActionAnswer>> action) =>
        UseAsync<ISessionActions, ActionAnswer>(actions =>
            action(actions, new SessionRequest(Guid.NewGuid(), session.Id)));

    /// <summary>Returns whether the agent may go on.</summary>
    public Task<bool> ReportAsync(SessionView session, decimal spent) =>
        UseAsync<IAgentSessions, bool>(sessions =>
            sessions.ReportAsync(session.Id, new SessionReport(spent, WasActive: true), default));

    public Task PauseAsync(bool isPaused) => PutAsync($"{Root}/pause", new { isPaused });

    public Task EndSessionAsync(SessionView session, string? problem = null, decimal spent = 0) =>
        UseAsync<IAgentSessions, bool>(async sessions =>
        {
            await sessions.EndAsync(session.Id, new SessionEnd(spent, problem), default);
            return true;
        });

    /// <summary>Lets <see cref="Agent"/> plan the outcome as a single task, which the founder approves.</summary>
    public async Task<Guid> StartOneTaskAsync()
    {
        var answer = await PlanOneTaskAsync();
        Assert.True(answer.Accepted, answer.Refusal);
        (await DecideAsync(Guid.NewGuid(), "ApprovePlan")).EnsureSuccessStatusCode();
        return Assert.Single(await ListTasksAsync()).Id;
    }

    /// <summary>Plans the outcome as a single task and has this commit submitted and approved.</summary>
    public async Task FinishAsync(string commit)
    {
        var answer = await PlanOneTaskAsync();
        Assert.True(answer.Accepted, answer.Refusal);
        await FinishOnlyTaskAsync(commit);
    }

    /// <summary>Has two more agents build and review the only task of the outcome.</summary>
    public async Task FinishOnlyTaskAsync(string commit)
    {
        var (_, builder) = await AddAgentAsync("Submit");
        var (_, reviewer) = await AddAgentAsync("ReportFinding", "ApproveReview");
        var work = new TaskInProgress(
            this, Assert.Single(await ListTasksAsync(), task => task.Assignment is null).Id, builder, reviewer);
        await work.TakeAsync();
        await work.SubmitAsync(commit);
        await work.ApproveAsync(commit);
    }

    public Task<ActionAnswer> PlanOneTaskAsync() =>
        ActAsync(lead => lead.PlanAsync(
            new AgentRequest(Guid.NewGuid(), Agent),
            Outcome,
            new([new("Write the file", "The file opens in Excel")]),
            default));

    public Task<List<SubmissionView>> ListSubmissionsAsync(Guid task) =>
        GetAsync<SubmissionView>($"{Root}/outcomes/{Outcome}/tasks/{task}/submissions");

    public Task<List<ProjectRepository>> ListRepositoriesAsync() => GetAsync<ProjectRepository>($"{Root}/repositories");

    public async Task<OutcomeView> GetOutcomeAsync() =>
        (await GetAsync<OutcomeView>($"{Root}/outcomes")).Single(outcome => outcome.Id == Outcome);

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

    /// <summary>Uses a service of the application in a scope of its own, like a separate request.</summary>
    public async Task<TResult> UseAsync<TService, TResult>(Func<TService, Task<TResult>> action)
        where TService : notnull
    {
        var services = platform?.Services
            ?? throw new InvalidOperationException("A test cannot look inside a program of its own.");
        await using var scope = await services.GetRequiredService<PlatformShell>().BeginScopeAsync(default);
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    private Task<HttpResponseMessage> PutDecisionAsync(Guid id, object decision) =>
        client.PutAsJsonAsync($"{Root}/outcomes/{Outcome}/decisions/{id}", decision);

    private async Task PutAsync(string path, object body) =>
        (await client.PutAsJsonAsync(path, body)).EnsureSuccessStatusCode();

    private async Task<List<T>> GetAsync<T>(string path) => (await client.GetFromJsonAsync<List<T>>(path))!;
}
