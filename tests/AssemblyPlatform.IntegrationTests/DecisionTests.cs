using System.Net;
using System.Net.Http.Json;
using AssemblyPlatform.Work;
using AssemblyPlatform.Work.Contracts;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>The founder approves plans and answers results, and agents cannot get around that.</summary>
public sealed class DecisionTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    private static readonly string FirstCommit = new('a', 40);
    private static readonly string SecondCommit = new('b', 40);

    [Fact]
    public async Task Work_starts_only_after_the_founder_approves_the_plan()
    {
        var team = await TestTeam.CreateAsync(platform, "Plan", "Assign");
        var (_, builder) = await team.AddAgentAsync("Submit");
        await PlanAsync(team, "Write the file");
        var task = Assert.Single(await team.ListTasksAsync()).Id;
        Assert.Equal("PlanProposed", (await team.GetOutcomeAsync()).State);

        var tooEarly = await AssignAsync(team, task, builder);
        await DecideAsync(team, "ApprovePlan");

        Assert.Equal("This outcome has no approved plan to work on.", tooEarly.Refusal);
        Assert.Equal("InProgress", (await team.GetOutcomeAsync()).State);
        AssertAccepted(await AssignAsync(team, task, builder));
    }

    [Fact]
    public async Task Work_starts_right_away_when_the_founder_chose_that()
    {
        var team = await TestTeam.CreateAsync(platform, ["Plan"], new { startOfWork = "RightAway" });

        await PlanAsync(team, "Write the file");

        Assert.Equal("InProgress", (await team.GetOutcomeAsync()).State);
    }

    [Fact]
    public async Task An_outcome_keeps_the_rules_it_was_stated_under()
    {
        var team = await TestTeam.CreateAsync(platform, "Plan");
        await team.SetRulesAsync(new { startOfWork = "RightAway" });

        await PlanAsync(team, "Write the file");

        Assert.Equal("PlanProposed", (await team.GetOutcomeAsync()).State);
    }

    [Fact]
    public async Task Asking_for_another_plan_replaces_the_first_one()
    {
        var team = await TestTeam.CreateAsync(platform, "Plan");
        await PlanAsync(team, "Write the file");

        await DecideAsync(team, "ChangePlan", "Start with a failing test.");
        AssertAccepted(await PlanAsync(team, "Write a failing test", "Write the file"));

        var tasks = await team.ListTasksAsync();
        Assert.Equal(["Write a failing test", "Write the file"], tasks.Select(task => task.Title));
        Assert.Equal("Start with a failing test.", Assert.Single(await team.ListDecisionsAsync()).Words);
    }

    [Fact]
    public async Task Approving_an_earlier_plan_does_not_approve_the_next_one()
    {
        var team = await TestTeam.CreateAsync(platform, "Plan");
        await PlanAsync(team, "Write the file");
        await DecideAsync(team, "ChangePlan", "Start with a failing test.");
        await PlanAsync(team, "Write a failing test");

        var stale = await team.DecideAsync(Guid.NewGuid(), "ApprovePlan", planNumber: 1);

        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("PlanProposed", (await team.GetOutcomeAsync()).State);
    }

    [Fact]
    public async Task Another_organization_sees_no_decisions_and_cannot_decide()
    {
        var team = (await FinishWorkAsync()).Team;
        using var client = platform.CreateFounder();
        var decisions = $"api/organizations/{Guid.NewGuid()}/outcomes/{team.Outcome}/decisions";

        var listed = await client.GetStringAsync(decisions, TestContext.Current.CancellationToken);
        var decided = await client.PutAsJsonAsync(
            $"{decisions}/{Guid.NewGuid()}",
            new { kind = "Reject", words = (string?)null, planNumber = (int?)null, commit = (string?)null, taskId = (Guid?)null, cap = (decimal?)null },
            TestContext.Current.CancellationToken);

        Assert.Equal("[]", listed);
        Assert.Equal(HttpStatusCode.NotFound, decided.StatusCode);
        Assert.Equal("Ready", (await team.GetOutcomeAsync()).State);
    }

    [Fact]
    public async Task The_result_reaches_the_founder_when_every_task_has_passed()
    {
        var work = await TaskInProgress.StartAsync(platform);
        await work.SubmitAsync(FirstCommit);
        Assert.Equal("InProgress", (await work.Team.GetOutcomeAsync()).State);

        await work.ApproveAsync(FirstCommit);

        var outcome = await work.Team.GetOutcomeAsync();
        Assert.Equal(("Ready", FirstCommit), (outcome.State, outcome.ResultCommit));
    }

    [Fact]
    public async Task Accepting_counts_only_for_the_version_the_founder_saw()
    {
        var work = await FinishWorkAsync();

        var stale = await work.Team.DecideAsync(Guid.NewGuid(), "Accept", commit: SecondCommit);
        var accepted = await work.Team.DecideAsync(Guid.NewGuid(), "Accept", commit: FirstCommit);

        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        Assert.Equal("Accepted", (await work.Team.GetOutcomeAsync()).State);
        Assert.Equal(FirstCommit, (await work.Team.ListDecisionsAsync())[^1].Commit);
    }

    [Fact]
    public async Task Asked_for_changes_become_new_tasks_and_a_new_result()
    {
        var work = await FinishWorkAsync();
        var team = work.Team;

        await DecideAsync(team, "AskForChanges", "Show how far the download is.", FirstCommit);
        AssertAccepted(await PlanAsync(team, "Show progress"));
        await DecideAsync(team, "ApprovePlan");

        var tasks = await team.ListTasksAsync();
        Assert.Equal(["Write the file", "Show progress"], tasks.Select(task => task.Title));
        var next = work with { Task = tasks[1].Id };
        AssertAccepted(await next.TakeAsync());
        AssertAccepted(await next.SubmitAsync(SecondCommit));
        AssertAccepted(await next.ApproveAsync(SecondCommit));
        Assert.Equal(("Ready", SecondCommit), await GetResultAsync(team));
    }

    [Fact]
    public async Task Changing_a_later_plan_keeps_the_finished_tasks()
    {
        var team = (await FinishWorkAsync()).Team;
        await DecideAsync(team, "AskForChanges", "Show how far the download is.", FirstCommit);
        await PlanAsync(team, "Show progress");

        await DecideAsync(team, "ChangePlan", "Only for large files.");

        Assert.Equal("Write the file", Assert.Single(await team.ListTasksAsync()).Title);
    }

    [Fact]
    public async Task Nothing_moves_after_the_founder_rejects()
    {
        var work = await TaskInProgress.StartAsync(platform);
        await DecideAsync(work.Team, "Reject", "We are replacing this page.");

        var submission = await work.SubmitAsync(FirstCommit);
        var secondThoughts = await work.Team.DecideAsync(Guid.NewGuid(), "Accept", commit: FirstCommit);

        Assert.Equal("The founder has closed this outcome.", submission.Refusal);
        Assert.Equal(HttpStatusCode.Conflict, secondThoughts.StatusCode);
        Assert.Equal("Rejected", (await work.Team.GetOutcomeAsync()).State);
    }

    [Fact]
    public async Task Repeating_a_decision_records_it_once()
    {
        var work = await FinishWorkAsync();
        var id = Guid.NewGuid();

        var responses = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => work.Team.DecideAsync(id, "Accept", commit: FirstCommit)));
        var reused = await work.Team.DecideAsync(id, "Reject");

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.NoContent, response.StatusCode));
        Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);
        Assert.Single(await work.Team.ListDecisionsAsync(), decision => decision.Kind == "Accept");
    }

    [Theory]
    [InlineData("ChangePlan")]
    [InlineData("AskForChanges")]
    public async Task Asking_for_something_else_needs_words(string kind)
    {
        var team = await TestTeam.CreateAsync(platform, "Plan");

        var response = await team.DecideAsync(Guid.NewGuid(), kind, words: " ");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<TaskInProgress> FinishWorkAsync()
    {
        var work = await TaskInProgress.StartAsync(platform);
        AssertAccepted(await work.SubmitAsync(FirstCommit));
        AssertAccepted(await work.ApproveAsync(FirstCommit));
        return work;
    }

    private static async Task<(string State, string? Commit)> GetResultAsync(TestTeam team)
    {
        var outcome = await team.GetOutcomeAsync();
        return (outcome.State, outcome.ResultCommit);
    }

    private static Task<ActionAnswer> PlanAsync(TestTeam team, params string[] titles) =>
        team.ActAsync(lead => lead.PlanAsync(
            new AgentRequest(Guid.NewGuid(), team.Agent),
            team.Outcome,
            new([.. titles.Select(title => new PlannedTask(title, "It works"))]),
            default));

    private static Task<ActionAnswer> AssignAsync(TestTeam team, Guid task, Guid agent) =>
        team.ActAsync(lead =>
            lead.AssignAsync(new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, task, agent, default));

    private static async Task DecideAsync(TestTeam team, string kind, string? words = null, string? commit = null)
    {
        var response = await team.DecideAsync(Guid.NewGuid(), kind, words, commit);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private static void AssertAccepted(ActionAnswer answer) => Assert.True(answer.Accepted, answer.Refusal);
}
