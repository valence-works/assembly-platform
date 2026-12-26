using AssemblyPlatform.Work.Contracts;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>Assembly decides who works next, from the record alone.</summary>
public sealed class SessionTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    private static readonly string FirstCommit = new('a', 40);
    private static readonly string SecondCommit = new('b', 40);

    [Fact]
    public async Task An_outcome_goes_from_plan_to_result_without_the_founder_passing_messages()
    {
        var team = await CreateLedTeamAsync();
        var (_, builder) = await team.AddAgentAsync("Submit");
        var (_, reviewer) = await team.AddAgentAsync("ReportFinding", "ApproveReview");

        await RunAsync(team, "Plan", (agent, request) => agent.PlanAsync(request, new(OneTask), default));
        await team.DecideAsync(Guid.NewGuid(), "ApprovePlan");
        var task = Assert.Single(await team.ListTasksAsync()).Id;
        await RunAsync(team, "Assign", (agent, request) => agent.AssignAsync(request, task, builder, default));
        var building = await team.WaitForSessionAsync("Build");
        Assert.Equal((builder, task), (building.AgentId, building.TaskId));
        await DoAsync(team, building, (agent, request) => agent.AcceptAssignmentAsync(request, default));
        await DoAsync(team, building, (agent, request) => agent.SubmitAsync(request, FirstCommit, "Done.", default));
        await team.EndSessionAsync(building);
        var review = await RunAsync(
            team, "Review", (agent, request) => agent.ReportFindingAsync(request, FirstCommit, "Not UTF-8.", default));
        Assert.Equal(reviewer, review.AgentId);
        await RunAsync(
            team, "Build", (agent, request) => agent.SubmitAsync(request, SecondCommit, "Fixed.", default), number: 2);
        await RunAsync(
            team,
            "Review",
            (agent, request) => agent.ApproveReviewAsync(request, SecondCommit, "Opened it.", default),
            number: 2);

        Assert.Equal("Ready", (await team.GetOutcomeAsync()).State);
        Assert.All(await team.ListSessionsAsync(), session => Assert.Equal("Finished", session.State));
    }

    [Fact]
    public async Task Tasks_are_built_one_after_the_other()
    {
        var team = await CreateLedTeamAsync(startOfWork: "RightAway");
        var (_, builder) = await team.AddAgentAsync("Submit");
        await RunAsync(
            team, "Plan", (agent, request) => agent.PlanAsync(request, new([.. OneTask, .. OneTask]), default));
        var tasks = await team.ListTasksAsync();

        var assigning = await team.WaitForSessionAsync("Assign");
        await DoAsync(team, assigning, (agent, request) => agent.AssignAsync(request, tasks[1].Id, builder, default));
        await DoAsync(team, assigning, (agent, request) => agent.AssignAsync(request, tasks[0].Id, builder, default));
        await team.EndSessionAsync(assigning);
        await team.WaitForWorkerAsync();

        var building = Assert.Single(await team.ListSessionsAsync(), session => session.Purpose == "Build");
        Assert.Equal(tasks[0].Id, building.TaskId);
    }

    [Fact]
    public async Task An_ended_session_can_change_nothing()
    {
        var team = await CreateLedTeamAsync();
        var session = await team.WaitForSessionAsync("Plan");
        await team.EndSessionAsync(session);

        var answer = await team.ActAsync(session, (agent, request) => agent.PlanAsync(request, new(OneTask), default));

        Assert.Equal("This session has ended. Stop working.", answer.Refusal);
        Assert.Equal("WaitingForPlan", (await team.GetOutcomeAsync()).State);
    }

    [Fact]
    public async Task Unfinished_work_is_tried_again_once_and_then_reaches_the_founder()
    {
        var team = await CreateLedTeamAsync();
        await team.EndSessionAsync(await team.WaitForSessionAsync("Plan"), "The agent crashed.");
        await team.EndSessionAsync(await team.WaitForSessionAsync("Plan", number: 2));
        await team.WaitForWorkerAsync();

        var sessions = await team.ListSessionsAsync();

        Assert.Equal(
            [("Failed", "The agent crashed."), ("Failed", null)],
            sessions.Select(session => (session.State, session.Problem)));
        Assert.Equal(
            "An agent stopped 2 times without finishing its work.", (await team.GetOutcomeAsync()).Obstacle?.Text);
    }

    [Fact]
    public async Task An_agent_goes_on_when_the_founder_answers_its_question()
    {
        var team = await CreateLedTeamAsync();
        await RunAsync(team, "Plan", (agent, request) => agent.AskFounderAsync(request, "Which columns?", default));
        await team.WaitForWorkerAsync();
        Assert.Equal("Finished", Assert.Single(await team.ListSessionsAsync()).State);

        await team.AnswerAsync(Assert.Single(await team.ListQuestionsAsync()).Id, "All of them.");

        Assert.Equal("Active", (await team.WaitForSessionAsync("Plan", number: 2)).State);
    }

    [Fact]
    public async Task Everyone_waits_while_the_founder_has_a_question()
    {
        var team = await CreateLedTeamAsync(startOfWork: "RightAway");
        var (_, builder) = await team.AddAgentAsync("Submit", "AskFounder");
        await RunAsync(team, "Plan", (agent, request) => agent.PlanAsync(request, new([.. OneTask, .. OneTask]), default));
        var task = (await team.ListTasksAsync())[0].Id;
        var assigning = await team.WaitForSessionAsync("Assign");
        await DoAsync(team, assigning, (agent, request) => agent.AssignAsync(request, task, builder, default));
        var building = await team.WaitForSessionAsync("Build");
        await DoAsync(team, assigning, (agent, request) => agent.AskFounderAsync(request, "Who does the rest?", default));
        await team.EndSessionAsync(assigning);

        var second = await team.ActAsync(
            building, (agent, request) => agent.AskFounderAsync(request, "Which columns?", default));
        await team.EndSessionAsync(building);
        await team.WaitForWorkerAsync();

        Assert.False(second.Accepted);
        Assert.DoesNotContain(await team.ListSessionsAsync(), session => session.State is "Active" or "Failed");
        await team.AnswerAsync(Assert.Single(await team.ListQuestionsAsync()).Id, "The same agent.");
        await team.WaitForSessionAsync("Build", number: 2);
    }

    [Fact]
    public async Task A_quick_answer_does_not_count_as_a_failure()
    {
        var team = await CreateLedTeamAsync();
        var session = await team.WaitForSessionAsync("Plan");
        await DoAsync(team, session, (agent, request) => agent.AskFounderAsync(request, "Which columns?", default));

        await team.AnswerAsync(Assert.Single(await team.ListQuestionsAsync()).Id, "All of them.");
        await team.EndSessionAsync(session);

        Assert.Equal("Finished", (await team.WaitForSessionAsync("Plan")).State);
    }

    [Fact]
    public async Task Picking_another_lead_does_not_start_the_same_work_twice()
    {
        var team = await CreateLedTeamAsync();
        var (_, successor) = await team.AddAgentAsync("Plan");
        await DoAsync(
            team,
            await team.WaitForSessionAsync("Plan"),
            (agent, request) => agent.AskFounderAsync(request, "Which columns?", default));

        await team.PickLeadAsync(successor);
        await team.AnswerAsync(Assert.Single(await team.ListQuestionsAsync()).Id, "All of them.");
        await team.WaitForWorkerAsync();

        Assert.Single(await team.ListSessionsAsync());
    }

    [Fact]
    public async Task Rejecting_an_outcome_stops_its_agents()
    {
        var team = await CreateLedTeamAsync();
        var session = await team.WaitForSessionAsync("Plan");

        await team.DecideAsync(Guid.NewGuid(), "Reject");
        await team.WaitForWorkerAsync();

        Assert.Equal("Stopped", Assert.Single(await team.ListSessionsAsync()).State);
        var answer = await team.ActAsync(session, (agent, request) => agent.PlanAsync(request, new(OneTask), default));
        Assert.False(answer.Accepted);
    }

    [Fact]
    public async Task The_founder_hears_what_is_missing()
    {
        var team = await TestTeam.CreateAsync(platform, "Plan", "Assign", "Submit", "ReportFinding", "ApproveReview");
        await team.WaitForWorkerAsync();
        Assert.Equal("This team has no lead.", (await team.GetOutcomeAsync()).Obstacle?.Text);

        var task = await team.StartOneTaskAsync();
        var work = new TaskInProgress(team, task, Builder: team.Agent, Reviewer: team.Agent);
        await work.TakeAsync();
        Assert.True((await work.SubmitAsync(FirstCommit)).Accepted);
        await team.WaitForWorkerAsync();

        Assert.Equal(
            "No other agent of this team may review \"Write the file\".", (await team.GetOutcomeAsync()).Obstacle?.Text);
    }

    [Fact]
    public async Task Only_an_agent_of_the_team_can_lead_it()
    {
        var team = await TestTeam.CreateAsync(platform);
        var other = await TestTeam.CreateAsync(platform);

        await Assert.ThrowsAsync<HttpRequestException>(() => team.PickLeadAsync(other.Agent));
    }

    private static PlannedTask[] OneTask => [new("Write the file", "The file opens in Excel")];

    private async Task<TestTeam> CreateLedTeamAsync(string startOfWork = "AfterApproval") =>
        await TestTeam.CreateLedAsync(platform, new { startOfWork }, "Plan", "Assign", "AskFounder");

    /// <summary>One action in a session that then ends, as a well-behaved agent would.</summary>
    private static async Task<SessionView> RunAsync(
        TestTeam team,
        string purpose,
        Func<ISessionActions, SessionRequest, Task<ActionAnswer>> action,
        int number = 1)
    {
        var session = await team.WaitForSessionAsync(purpose, number);
        await DoAsync(team, session, action);
        await team.EndSessionAsync(session);
        return session;
    }

    private static async Task DoAsync(
        TestTeam team,
        SessionView session,
        Func<ISessionActions, SessionRequest, Task<ActionAnswer>> action)
    {
        var answer = await team.ActAsync(session, action);
        Assert.True(answer.Accepted, answer.Refusal);
    }
}
