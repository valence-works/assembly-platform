using AssemblyPlatform.Repositories.Contracts;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>How a reviewed result gets into its repository, and who merges it.</summary>
public sealed class DeliveryTests(GitHubFixture platform) : IClassFixture<GitHubFixture>
{
    [Fact]
    public async Task The_founder_merges_the_pull_request()
    {
        var (team, pull) = await FinishAsync("ByFounder");
        Assert.Equal("Customers can export invoices", pull.Title);

        (await team.AcceptAsync()).EnsureSuccessStatusCode();
        await WaitForLooksAsync(pull);
        Assert.Equal("Open", (await team.GetOutcomeAsync()).Delivery?.State);
        await platform.GitHub.MergeAsync(pull);

        await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.State == "Merged");
        Assert.Equal(
            ["ResultReady", "PullRequestOpened", "ResultAccepted", "ResultMerged"],
            (await team.ListHistoryAsync()).Select(entry => entry.Kind).TakeLast(4));
    }

    [Fact]
    public async Task Merging_on_GitHub_accepts_the_result()
    {
        var (team, pull) = await FinishAsync("ByFounder");

        await platform.GitHub.MergeAsync(pull);

        Assert.Equal("Accepted", (await team.WaitForOutcomeAsync(outcome => outcome.State != "Ready")).State);
    }

    [Fact]
    public async Task Assembly_merges_once_the_founder_accepts()
    {
        var (team, pull) = await FinishAsync("OnAcceptance");
        await WaitForLooksAsync(pull);
        Assert.False(pull.IsMerged);

        (await team.AcceptAsync()).EnsureSuccessStatusCode();

        await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.State == "Merged");
        Assert.True(pull.IsMerged);
    }

    [Fact]
    public async Task Assembly_merges_a_reviewed_result_only_when_every_check_passed()
    {
        var (team, pull) = await FinishAsync("AfterReview", mergeableState: "unstable");
        var held = await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.Problem is not null);
        Assert.Equal("GitHub does not allow merging yet, or a check has not passed.", held.Delivery?.Problem);
        Assert.False(pull.IsMerged);

        pull.MergeableState = "clean";

        var merged = await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.State == "Merged");
        Assert.Equal("Accepted", merged.State);
        Assert.Null(merged.Delivery?.Problem);
    }

    [Fact]
    public async Task Assembly_never_merges_what_was_not_reviewed()
    {
        var (team, pull) = await FinishAsync("OnAcceptance");
        await platform.GitHub.AddCommitAsync(pull);

        (await team.AcceptAsync()).EnsureSuccessStatusCode();

        var held = await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.Problem is not null);
        Assert.StartsWith("Somebody changed the branch", held.Delivery?.Problem, StringComparison.Ordinal);
        Assert.False(pull.IsMerged);
    }

    [Fact]
    public async Task Rejecting_closes_the_pull_request()
    {
        var (team, pull) = await FinishAsync("AfterReview", mergeableState: "blocked");

        (await team.DecideAsync(Guid.NewGuid(), "Reject")).EnsureSuccessStatusCode();

        await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.State == "Withdrawn");
        Assert.Equal("closed", pull.State);
        Assert.False(pull.IsMerged);
    }

    /// <summary>Has a result built and reviewed, and returns the pull request Assembly opened for it.</summary>
    private async Task<(TestTeam Team, FakePullRequest Pull)> FinishAsync(
        string merging,
        string mergeableState = "clean")
    {
        platform.GitHub.NewState = mergeableState;
        var url = await platform.CreateRepositoryAsync();
        var team = await TestTeam.CreateAsync(
            platform, ["Plan", "Assign"], new { startOfWork = "RightAway", merging }, url);
        var commit = await team.UseAsync<ISourceCode, string>(async sourceCode =>
            await platform.BuildAsync(sourceCode, Assert.Single(await team.ListRepositoriesAsync())));
        await team.FinishAsync(commit);
        await team.WaitForWorkerAsync();
        var outcome = await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.PullRequestUrl is not null);
        return (team, platform.GitHub.Find(outcome.Delivery!.PullRequestUrl!));
    }

    /// <summary>Waits until Assembly saw the pull request again, and could have done something about it.</summary>
    private static async Task WaitForLooksAsync(FakePullRequest pull)
    {
        var enough = pull.Looks + 2;
        while (pull.Looks < enough)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }
}
