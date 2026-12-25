using AssemblyPlatform.Work;
using AssemblyPlatform.Work.Contracts;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>A builder submits versions, and another agent judges the exact commit.</summary>
public sealed class ReviewTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    private static readonly string FirstCommit = new('a', 40);
    private static readonly string SecondCommit = new('b', 40);

    [Fact]
    public async Task A_finding_sends_a_version_back_and_the_next_one_can_pass()
    {
        var work = await StartWorkAsync();

        AssertAccepted(await work.SubmitAsync(FirstCommit));
        AssertAccepted(await work.ReportFindingAsync(FirstCommit, "Amounts break the columns in Dutch."));
        AssertAccepted(await work.SubmitAsync(SecondCommit));
        AssertAccepted(await work.ApproveAsync(SecondCommit));

        var versions = await work.ListSubmissionsAsync();
        Assert.Equal([(1, "SentBack"), (2, "Approved")], versions.Select(v => (v.Number, v.State)));
        var finding = Assert.Single(versions[0].Findings);
        Assert.Equal((work.Reviewer, "Amounts break the columns in Dutch."), (finding.AgentId, finding.Text));
        Assert.Null(versions[0].Approval);
        Assert.Equal(work.Reviewer, versions[1].Approval?.AgentId);
    }

    [Fact]
    public async Task An_approval_counts_only_for_the_latest_commit()
    {
        var work = await StartWorkAsync();
        await work.SubmitAsync(FirstCommit);
        await work.SubmitAsync(SecondCommit);

        var answer = await work.ApproveAsync(FirstCommit);

        Assert.Equal("That is not the latest version of this task.", answer.Refusal);
        Assert.All(await work.ListSubmissionsAsync(), version => Assert.Equal("InReview", version.State));
    }

    [Fact]
    public async Task A_version_with_a_finding_cannot_be_approved()
    {
        var work = await StartWorkAsync();
        await work.SubmitAsync(FirstCommit);
        await work.ReportFindingAsync(FirstCommit, "The file is empty.");

        var answer = await work.ApproveAsync(FirstCommit);

        Assert.Equal("This version has a finding. Review the next one.", answer.Refusal);
        Assert.Equal("SentBack", Assert.Single(await work.ListSubmissionsAsync()).State);
    }

    [Fact]
    public async Task A_finding_cannot_be_dodged_by_submitting_an_earlier_commit_again()
    {
        var work = await StartWorkAsync();
        await work.SubmitAsync(FirstCommit);
        await work.ReportFindingAsync(FirstCommit, "The file is empty.");
        Assert.Equal(
            "This commit was submitted before. Submit a new one.",
            (await work.SubmitAsync(FirstCommit)).Refusal);

        await work.SubmitAsync(SecondCommit);

        Assert.False((await work.SubmitAsync(FirstCommit)).Accepted);
        Assert.Equal(2, (await work.ListSubmissionsAsync()).Count);
    }

    [Fact]
    public async Task Another_team_cannot_judge_or_see_a_version()
    {
        var work = await StartWorkAsync();
        var other = await StartWorkAsync();
        await work.SubmitAsync(FirstCommit);
        await other.SubmitAsync(FirstCommit);

        var throughTheirOutcome = await (work with { Reviewer = other.Reviewer }).ApproveAsync(FirstCommit);
        var throughMyOutcome = await (other with { Task = work.Task }).ApproveAsync(FirstCommit);
        var submission = await (other with { Task = work.Task }).SubmitAsync(SecondCommit);

        Assert.Equal("There is no such outcome.", throughTheirOutcome.Refusal);
        Assert.Equal("That is not the latest version of this task.", throughMyOutcome.Refusal);
        Assert.Equal("This task is not yours.", submission.Refusal);
        Assert.Equal("InReview", Assert.Single(await work.ListSubmissionsAsync()).State);
        Assert.Empty(await (other with { Task = work.Task }).ListSubmissionsAsync());
    }

    [Fact]
    public async Task Nobody_judges_a_task_they_worked_on()
    {
        var work = await StartWorkAsync("Submit", "ReportFinding", "ApproveReview");
        await work.SubmitAsync(FirstCommit);

        var version = new TaskVersion(work.Team.Outcome, work.Task, FirstCommit);
        var approval = await work.Team.ActAsync(actions =>
            actions.ApproveReviewAsync(NewRequest(work.Builder), version, "Looks good.", default));
        var finding = await work.Team.ActAsync(actions =>
            actions.ReportFindingAsync(NewRequest(work.Builder), version, "Too slow.", default));

        Assert.Equal("You worked on this task, so another agent has to review it.", approval.Refusal);
        Assert.Equal("You worked on this task, so another agent has to review it.", finding.Refusal);
        Assert.Equal("InReview", Assert.Single(await work.ListSubmissionsAsync()).State);
    }

    [Fact]
    public async Task Only_the_agent_that_holds_the_task_can_submit()
    {
        var work = await StartWorkAsync();
        var (_, other) = await work.Team.AddAgentAsync("Submit");

        var answer = await work.Team.ActAsync(actions => actions.SubmitAsync(
            NewRequest(other), new TaskVersion(work.Team.Outcome, work.Task, FirstCommit), "Mine.", default));

        Assert.Equal("This task is not yours.", answer.Refusal);
        Assert.Empty(await work.ListSubmissionsAsync());
    }

    [Fact]
    public async Task A_task_that_passed_takes_no_more_versions_or_findings()
    {
        var work = await StartWorkAsync();
        await work.SubmitAsync(FirstCommit);
        await work.ApproveAsync(FirstCommit);

        Assert.Equal("This task already passed its review.", (await work.SubmitAsync(SecondCommit)).Refusal);
        Assert.Equal(
            "This version already passed its review.",
            (await work.ReportFindingAsync(FirstCommit, "Too late.")).Refusal);
        Assert.Equal("Approved", Assert.Single(await work.ListSubmissionsAsync()).State);
    }

    [Fact]
    public async Task A_finding_and_an_approval_at_once_leave_one_verdict()
    {
        var work = await StartWorkAsync();
        await work.SubmitAsync(FirstCommit);

        var answers = await Task.WhenAll(
            work.ApproveAsync(FirstCommit),
            work.ReportFindingAsync(FirstCommit, "The file is empty."));

        Assert.Single(answers, answer => answer.Accepted);
        var version = Assert.Single(await work.ListSubmissionsAsync());
        Assert.Equal(answers[0].Accepted ? ("Approved", 0) : ("SentBack", 1), (version.State, version.Findings.Count));
    }

    [Fact]
    public async Task Repeating_a_submission_after_a_crash_adds_one_version()
    {
        var work = await StartWorkAsync();
        var request = NewRequest(work.Builder);
        var version = new TaskVersion(work.Team.Outcome, work.Task, FirstCommit);

        foreach (var _ in Enumerable.Range(0, 2))
        {
            AssertAccepted(await work.Team.ActAsync(actions =>
                actions.SubmitAsync(request, version, "Streams the file.", default)));
        }

        Assert.Single(await work.ListSubmissionsAsync());
    }

    [Theory]
    [InlineData("abc1234")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("main")]
    public async Task A_version_is_named_by_its_full_commit_hash(string commit)
    {
        var work = await StartWorkAsync();

        Assert.False((await work.SubmitAsync(commit)).Accepted);

        Assert.Empty(await work.ListSubmissionsAsync());
    }

    private Task<TaskInProgress> StartWorkAsync(params string[] builderPermissions) =>
        TaskInProgress.StartAsync(platform, builderPermissions);

    private static AgentRequest NewRequest(Guid agent) => new(Guid.NewGuid(), agent);

    private static void AssertAccepted(ActionAnswer answer) => Assert.True(answer.Accepted, answer.Refusal);
}
