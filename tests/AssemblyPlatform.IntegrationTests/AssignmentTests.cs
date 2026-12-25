using AssemblyPlatform.Work.Contracts;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>A lead hands tasks to agents, and a handoff counts only once the agent accepts it.</summary>
public sealed class AssignmentTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    [Fact]
    public async Task A_task_changes_hands_when_the_agent_accepts_it()
    {
        var (team, task) = await CreatePlannedTeamAsync();
        var (_, builder) = await team.AddAgentAsync("Submit");
        Assert.Null((await GetTaskAsync(team)).Assignment);

        AssertAccepted(await AssignAsync(team, task, builder));
        Assert.Equal(new AssignmentView(builder, "Offered"), (await GetTaskAsync(team)).Assignment);

        AssertAccepted(await AcceptAsync(team, task, builder));
        Assert.Equal(new AssignmentView(builder, "Accepted"), (await GetTaskAsync(team)).Assignment);
    }

    [Fact]
    public async Task An_offer_nobody_accepted_can_go_to_another_agent()
    {
        var (team, task) = await CreatePlannedTeamAsync();
        var (_, first) = await team.AddAgentAsync("Submit");
        var (_, second) = await team.AddAgentAsync("Submit");
        await AssignAsync(team, task, first);

        AssertAccepted(await AssignAsync(team, task, second));

        Assert.Equal("This task is not offered to you.", (await AcceptAsync(team, task, first)).Refusal);
        AssertAccepted(await AcceptAsync(team, task, second));
    }

    [Fact]
    public async Task An_accepted_task_cannot_be_offered_to_another_agent()
    {
        var (team, task) = await CreatePlannedTeamAsync();
        var (_, first) = await team.AddAgentAsync("Submit");
        var (_, second) = await team.AddAgentAsync("Submit");
        await AssignAsync(team, task, first);
        await AcceptAsync(team, task, first);

        var answer = await AssignAsync(team, task, second);

        Assert.Equal("An agent has already accepted this task.", answer.Refusal);
        Assert.Equal(new AssignmentView(first, "Accepted"), (await GetTaskAsync(team)).Assignment);
    }

    [Fact]
    public async Task Accepting_while_the_task_is_offered_elsewhere_leaves_one_agent_on_it()
    {
        var (team, task) = await CreatePlannedTeamAsync();
        var (_, first) = await team.AddAgentAsync("Submit");
        var (_, second) = await team.AddAgentAsync("Submit");
        await AssignAsync(team, task, first);

        var answers = await Task.WhenAll(AcceptAsync(team, task, first), AssignAsync(team, task, second));

        Assert.Single(answers, answer => answer.Accepted);
        var expected = answers[0].Accepted
            ? new AssignmentView(first, "Accepted")
            : new AssignmentView(second, "Offered");
        Assert.Equal(expected, (await GetTaskAsync(team)).Assignment);
    }

    [Fact]
    public async Task Repeating_a_request_after_a_crash_changes_nothing()
    {
        var (team, task) = await CreatePlannedTeamAsync();
        var (_, builder) = await team.AddAgentAsync("Submit");
        var assign = NewRequest(team.Agent);
        var accept = NewRequest(builder);

        AssertAccepted(await team.ActAsync(a => a.AssignAsync(assign, team.Outcome, task, builder, default)));
        AssertAccepted(await team.ActAsync(a => a.AcceptAssignmentAsync(accept, team.Outcome, task, default)));
        AssertAccepted(await team.ActAsync(a => a.AssignAsync(assign, team.Outcome, task, builder, default)));
        AssertAccepted(await team.ActAsync(a => a.AcceptAssignmentAsync(accept, team.Outcome, task, default)));

        Assert.Equal(new AssignmentView(builder, "Accepted"), (await GetTaskAsync(team)).Assignment);
        Assert.Equal(["Plan", "Assign", "AcceptAssignment"], (await team.ListRequestsAsync()).Select(r => r.Action));
    }

    [Fact]
    public async Task Only_a_role_that_may_assign_can_hand_out_tasks()
    {
        var (team, task) = await CreatePlannedTeamAsync();
        var (_, builder) = await team.AddAgentAsync("Submit");

        var answer = await team.ActAsync(actions => actions.AssignAsync(
            NewRequest(builder), team.Outcome, task, builder, default));

        Assert.Equal("This role does not have the permission Assign.", answer.Refusal);
        Assert.Null((await GetTaskAsync(team)).Assignment);
    }

    [Fact]
    public async Task A_task_goes_only_to_an_agent_that_may_submit_work()
    {
        var (team, task) = await CreatePlannedTeamAsync();
        var (_, reviewer) = await team.AddAgentAsync("ApproveReview");

        var answer = await AssignAsync(team, task, reviewer);

        Assert.Equal("That agent's role may not submit work.", answer.Refusal);
        Assert.Null((await GetTaskAsync(team)).Assignment);
    }

    [Fact]
    public async Task An_agent_that_may_no_longer_submit_work_cannot_accept_a_task()
    {
        var (team, task) = await CreatePlannedTeamAsync();
        var (role, builder) = await team.AddAgentAsync("Submit");
        await AssignAsync(team, task, builder);
        await team.SetPermissionsAsync(role);

        var answer = await AcceptAsync(team, task, builder);

        Assert.Equal("This role does not have the permission Submit.", answer.Refusal);
        Assert.Equal(new AssignmentView(builder, "Offered"), (await GetTaskAsync(team)).Assignment);
    }

    [Fact]
    public async Task A_lead_that_keeps_its_session_sees_what_others_did_meanwhile()
    {
        var (team, task) = await CreatePlannedTeamAsync();
        var (_, first) = await team.AddAgentAsync("Submit");
        var (_, second) = await team.AddAgentAsync("Submit");

        var answer = await team.ActAsync(async lead =>
        {
            await lead.AssignAsync(NewRequest(team.Agent), team.Outcome, task, first, default);
            AssertAccepted(await AcceptAsync(team, task, first));
            return await lead.AssignAsync(NewRequest(team.Agent), team.Outcome, task, second, default);
        });

        Assert.Equal("An agent has already accepted this task.", answer.Refusal);
        Assert.Equal(new AssignmentView(first, "Accepted"), (await GetTaskAsync(team)).Assignment);
    }

    [Fact]
    public async Task Tasks_and_agents_of_another_organization_do_not_exist_here()
    {
        var (team, task) = await CreatePlannedTeamAsync();
        var (_, builder) = await team.AddAgentAsync("Submit");
        var (otherTeam, otherTask) = await CreatePlannedTeamAsync();
        var (_, otherBuilder) = await otherTeam.AddAgentAsync("Submit");

        Assert.Equal("There is no such agent.", (await AssignAsync(team, task, otherBuilder)).Refusal);
        Assert.Equal("There is no such task.", (await AssignAsync(team, otherTask, builder)).Refusal);
        Assert.Null((await GetTaskAsync(team)).Assignment);
        Assert.Null((await GetTaskAsync(otherTeam)).Assignment);
    }

    [Fact]
    public async Task Another_team_of_the_organization_has_no_part_in_the_work()
    {
        var (team, task) = await CreatePlannedTeamAsync();
        var secondTeam = await team.AddTeamAsync();
        var (_, builder) = await team.AddAgentToAsync(secondTeam, "Submit");
        var (_, lead) = await team.AddAgentToAsync(secondTeam, "Assign");

        var toOutsider = await AssignAsync(team, task, builder);
        var byOutsider = await team.ActAsync(actions =>
            actions.AssignAsync(NewRequest(lead), team.Outcome, task, builder, default));

        Assert.Equal("There is no such agent.", toOutsider.Refusal);
        Assert.Equal("There is no such outcome.", byOutsider.Refusal);
        Assert.Null((await GetTaskAsync(team)).Assignment);
    }

    private async Task<(TestTeam Team, Guid Task)> CreatePlannedTeamAsync()
    {
        var team = await TestTeam.CreateAsync(platform, "Plan", "Assign");
        AssertAccepted(await team.ActAsync(actions => actions.PlanAsync(
            NewRequest(team.Agent),
            team.Outcome,
            [new PlannedTask("Write the file", "The file opens in Excel")],
            default)));
        return (team, (await GetTaskAsync(team)).Id);
    }

    private static AgentRequest NewRequest(Guid agent) => new(Guid.NewGuid(), agent);

    private static async Task<TaskView> GetTaskAsync(TestTeam team) => Assert.Single(await team.ListTasksAsync());

    private static Task<ActionAnswer> AssignAsync(TestTeam team, Guid task, Guid agent) =>
        team.ActAsync(actions => actions.AssignAsync(
            NewRequest(team.Agent), team.Outcome, task, agent, default));

    private static Task<ActionAnswer> AcceptAsync(TestTeam team, Guid task, Guid agent) =>
        team.ActAsync(actions => actions.AcceptAssignmentAsync(
            NewRequest(agent), team.Outcome, task, default));

    private static void AssertAccepted(ActionAnswer answer) => Assert.True(answer.Accepted, answer.Refusal);
}
