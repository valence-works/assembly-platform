using AssemblyPlatform.Work.Contracts;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>An agent remembers nothing, so its briefing has to hold everything.</summary>
public sealed class BriefingTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    private static readonly string FirstCommit = new('a', 40);
    private static readonly string SecondCommit = new('b', 40);

    [Fact]
    public async Task A_builder_hears_what_the_founder_and_the_reviewer_said()
    {
        var team = await TestTeam.CreateLedAsync(platform, rules: null, "Plan", "Assign", "AskFounder");
        var (_, builder) = await team.AddAgentAsync("Submit");
        await team.AddAgentAsync("ReportFinding", "ApproveReview");
        var planning = await team.WaitForSessionAsync("Plan");
        await team.ActAsync(planning, (agent, request) => agent.AskFounderAsync(request, "Which columns?", default));
        await team.AnswerAsync(Assert.Single(await team.ListQuestionsAsync()).Id, "All of them.");
        await team.ActAsync(planning, (agent, request) => agent.PlanAsync(request, new(TwoTasks), default));
        await team.EndSessionAsync(planning);
        await team.DecideAsync(Guid.NewGuid(), "ApprovePlan", "Keep it small.");
        var tasks = await team.ListTasksAsync();
        var assigning = await team.WaitForSessionAsync("Assign");
        await team.ActAsync(assigning, (agent, request) => agent.AssignAsync(request, tasks[0].Id, builder, default));

        var building = await team.WaitForSessionAsync("Build");
        Assert.False((await FindAsync(team, building)).Tasks[0].IsAccepted);
        await team.ActAsync(building, (agent, request) => agent.AcceptAssignmentAsync(request, default));
        await team.ActAsync(building, (agent, request) => agent.SubmitAsync(request, FirstCommit, "Done.", default));
        await team.EndSessionAsync(building, spent: 2);
        var review = await team.WaitForSessionAsync("Review");
        await team.ActAsync(
            review, (agent, request) => agent.ReportFindingAsync(request, FirstCommit, "Not UTF-8.", default));
        await team.EndSessionAsync(review);

        var briefing = await FindAsync(team, await team.WaitForSessionAsync("Build", number: 2));

        Assert.Equal((builder, SessionPurpose.Build), (briefing.AgentId, briefing.Purpose));
        Assert.Equal("Customers can export invoices", briefing.Statement);
        Assert.Equal("Keep it small.", Assert.Single(briefing.FounderWords));
        Assert.Equal(new BriefedQuestion("Which columns?", "All of them."), Assert.Single(briefing.Questions));
        var task = briefing.Tasks[0];
        Assert.Equal((tasks[0].Id, true, 2), (briefing.TaskId, task.IsAccepted, task.Spent));
        var version = Assert.Single(task.Versions);
        Assert.Equal((FirstCommit, "Done.", false), (version.Commit, version.Summary, version.IsApproved));
        Assert.Equal("Not UTF-8.", Assert.Single(version.Findings));
        Assert.Null(briefing.StartCommit);
        Assert.Null(briefing.Tasks[1].AgentId);
    }

    [Fact]
    public async Task The_next_task_starts_from_the_newest_approved_version()
    {
        var team = await TestTeam.CreateLedAsync(
            platform, new { startOfWork = "RightAway" }, "Plan", "Assign", "Submit");
        var (_, reviewer) = await team.AddAgentAsync("ReportFinding", "ApproveReview");
        var planning = await team.WaitForSessionAsync("Plan");
        await team.ActAsync(planning, (agent, request) => agent.PlanAsync(request, new(TwoTasks), default));
        await team.EndSessionAsync(planning);
        var tasks = await team.ListTasksAsync();
        var work = new TaskInProgress(team, tasks[0].Id, team.Agent, reviewer);
        await work.TakeAsync();
        await (work with { Task = tasks[1].Id }).TakeAsync();

        await work.SubmitAsync(FirstCommit);
        await work.ReportFindingAsync(FirstCommit, "Not UTF-8.");
        await work.SubmitAsync(SecondCommit);
        await work.ApproveAsync(SecondCommit);
        await team.WaitForWorkerAsync();

        var next = Assert.Single(await team.ListSessionsAsync(), session => session.TaskId == tasks[1].Id);
        Assert.Equal(SecondCommit, (await FindAsync(team, next)).StartCommit);
    }

    [Fact]
    public async Task A_lead_hears_about_other_open_work_in_the_project_only()
    {
        var team = await TestTeam.CreateLedAsync(platform, rules: null, "Plan");
        var open = await team.StateAnotherOutcomeAsync();
        var closed = await team.StateAnotherOutcomeAsync();
        await closed.DecideAsync(Guid.NewGuid(), "Reject");
        await TestTeam.CreateLedAsync(platform, rules: null, "Plan");

        var briefing = await FindAsync(team, await team.WaitForSessionAsync("Plan"));

        Assert.Equal(open.Outcome, Assert.Single(briefing.OtherOutcomes).Id);
    }

    [Fact]
    public async Task Only_active_sessions_need_an_agent()
    {
        var team = await TestTeam.CreateLedAsync(platform, rules: null, "Plan");
        var first = await team.WaitForSessionAsync("Plan");
        await team.EndSessionAsync(first);
        var second = await team.WaitForSessionAsync("Plan", number: 2);
        await team.ReportAsync(second, spent: 1.5m);

        var active = await team.UseAsync<ISessionBriefings, List<ActiveSession>>(
            briefings => briefings.ListActiveAsync(default));

        Assert.DoesNotContain(active, session => session.Id == first.Id);
        Assert.Contains(new ActiveSession(second.Id, team.Agent, 1.5m), active);
    }

    private static PlannedTask[] TwoTasks =>
        [new("Write the file", "The file opens in Excel"), new("Add a button", "It downloads the file")];

    private static async Task<SessionBriefing> FindAsync(TestTeam team, SessionView session) =>
        (await team.UseAsync<ISessionBriefings, SessionBriefing?>(
            briefings => briefings.FindAsync(session.Id, default)))!;
}
