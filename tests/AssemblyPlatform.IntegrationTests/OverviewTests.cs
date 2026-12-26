using AssemblyPlatform.Work;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>The founder sees at a glance how far everything is, and what waits for an answer.</summary>
public sealed class OverviewTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    private static readonly string FirstCommit = new('a', 40);
    private static readonly string SecondCommit = new('b', 40);

    [Fact]
    public async Task A_task_is_followed_until_it_passes()
    {
        var team = await TestTeam.CreateAsync(platform, "Plan", "Assign");
        var (_, builder) = await team.AddAgentAsync("Submit");
        var (_, reviewer) = await team.AddAgentAsync("ReportFinding", "ApproveReview");
        var work = new TaskInProgress(team, await team.StartOneTaskAsync(), builder, reviewer);
        Assert.Equal("Waiting", await GetTaskStateAsync(team));

        await work.TakeAsync();
        Assert.Equal("Building", await GetTaskStateAsync(team));

        await work.SubmitAsync(FirstCommit);
        Assert.Equal("InReview", await GetTaskStateAsync(team));

        await work.ReportFindingAsync(FirstCommit, "Amounts break the columns.");
        Assert.Equal("BeingFixed", await GetTaskStateAsync(team));

        await work.SubmitAsync(SecondCommit);
        await work.ApproveAsync(SecondCommit);
        Assert.Equal("Passed", await GetTaskStateAsync(team));
    }

    [Fact]
    public async Task The_founder_is_called_for_a_plan_a_question_a_result_and_merging()
    {
        var team = await TestTeam.CreateLedAsync(platform, null, "Plan", "Assign", "AskFounder");
        Assert.Null((await team.GetOutcomeAsync()).NeedsYou);

        await team.ActAsync(lead => lead.AskFounderAsync(
            new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, "Which format?", default));
        var asked = await team.GetOutcomeAsync();
        Assert.Equal(("AnswerQuestion", "Which format?"), (asked.NeedsYou, asked.Question?.Text));

        (await team.AnswerAsync(asked.Question!.Id, "CSV")).EnsureSuccessStatusCode();
        Assert.Null((await team.GetOutcomeAsync()).Question);

        await team.PlanOneTaskAsync();
        Assert.Equal("JudgePlan", (await team.GetOutcomeAsync()).NeedsYou);

        (await team.DecideAsync(Guid.NewGuid(), "ApprovePlan")).EnsureSuccessStatusCode();
        await team.FinishOnlyTaskAsync(FirstCommit);
        Assert.Equal("JudgeResult", (await team.GetOutcomeAsync()).NeedsYou);

        (await team.AcceptAsync()).EnsureSuccessStatusCode();
        Assert.Equal("MergeResult", (await team.GetOutcomeAsync()).NeedsYou);
    }

    [Fact]
    public async Task The_founder_is_called_when_work_cannot_go_on()
    {
        // Nobody leads this team.
        var team = await TestTeam.CreateAsync(platform, "Submit");
        await team.WaitForWorkerAsync();

        Assert.Equal("SolveObstacle", (await team.GetOutcomeAsync()).NeedsYou);
    }

    private static async Task<string> GetTaskStateAsync(TestTeam team) =>
        Assert.Single((await team.GetOutcomeAsync()).Tasks).State;
}
