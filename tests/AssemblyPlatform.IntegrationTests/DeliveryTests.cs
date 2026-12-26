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
        var accepted = await team.GetOutcomeAsync();
        Assert.Equal(("Open", "MergeResult"), (accepted.Delivery?.State, accepted.NeedsYou));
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
        Assert.Null(held.NeedsYou);

        pull.UpdatedAt = DateTimeOffset.UtcNow.AddHours(-2);
        await team.WaitForOutcomeAsync(outcome => outcome.NeedsYou == "SolveDelivery");

        pull.MergeableState = "clean";

        var merged = await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.State == "Merged");
        Assert.Equal("Accepted", merged.State);
        Assert.Null(merged.Delivery?.Problem);
    }

    [Fact]
    public async Task Checks_get_time_to_start()
    {
        var (team, pull) = await FinishAsync("OnAcceptance");
        pull.UpdatedAt = DateTimeOffset.UtcNow.AddHours(1);

        (await team.AcceptAsync()).EnsureSuccessStatusCode();
        await WaitForLooksAsync(pull);
        Assert.False(pull.IsMerged);

        pull.UpdatedAt = DateTimeOffset.UtcNow;
        await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.State == "Merged");
    }

    [Fact]
    public async Task A_version_after_one_that_was_merged_has_to_be_merged_too()
    {
        var (team, pull) = await FinishAsync("ByFounder");
        var first = (await team.GetOutcomeAsync()).ResultCommit;
        pull.WhileLooking = async () =>
        {
            pull.WhileLooking = null;
            await platform.GitHub.MergeAsync(pull);
            (await team.AskForChangesAsync("Use commas")).EnsureSuccessStatusCode();
        };
        await WaitUntilAsync(() => pull.WhileLooking is null);
        await team.WaitForWorkerAsync();
        platform.GitHub.LosesNextAnswer = true;

        var second = await BuildAsync(team, first);

        var delivered = await team.WaitForOutcomeAsync(outcome =>
            outcome.Delivery is { Problem: null } delivery && delivery.Commit == second);
        Assert.Equal("Ready", delivered.State);
        Assert.NotEqual(pull, platform.GitHub.Find(delivered.Delivery!.PullRequestUrl!));
    }

    [Fact]
    public async Task Merging_a_version_does_not_accept_a_newer_one_that_got_ready_meanwhile()
    {
        var (team, pull) = await FinishAsync("ByFounder");
        var first = (await team.GetOutcomeAsync()).ResultCommit;
        var second = new TaskCompletionSource<string>();
        pull.WhileLooking = async () =>
        {
            pull.WhileLooking = null;
            await platform.GitHub.MergeAsync(pull);
            (await team.AskForChangesAsync("Use commas")).EnsureSuccessStatusCode();
            await team.WaitForWorkerAsync();
            second.SetResult(await BuildAsync(team, first));
        };

        var commit = await second.Task.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

        var delivered = await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.Commit == commit);
        Assert.Equal("Ready", delivered.State);
        Assert.NotEqual(pull, platform.GitHub.Find(delivered.Delivery!.PullRequestUrl!));
    }

    [Fact]
    public async Task Assembly_does_not_merge_into_another_branch()
    {
        var (team, pull) = await FinishAsync("OnAcceptance");
        pull.Base = "experiment";

        (await team.AcceptAsync()).EnsureSuccessStatusCode();

        var held = await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.Problem is not null);
        Assert.StartsWith("The pull request goes to experiment", held.Delivery?.Problem, StringComparison.Ordinal);
        Assert.False(pull.IsMerged);
    }

    [Fact]
    public async Task Merging_into_another_branch_does_not_count_until_it_reaches_the_default_branch()
    {
        var (team, pull) = await FinishAsync("ByFounder");
        pull.Base = "experiment";

        await platform.GitHub.MergeAsync(pull);

        var held = await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.Problem is not null);
        Assert.Equal(
            $"The pull request was merged into experiment. Merge {pull.Branch} into main with a merge commit to go on.",
            held.Delivery?.Problem);
        Assert.Equal("Ready", held.State);

        var url = Assert.Single(await team.ListRepositoriesAsync()).Url;
        await TestGit.RunAsync(platform.PathOf(url), "update-ref", "refs/heads/main", $"refs/heads/{pull.Branch}");
        await team.WaitForOutcomeAsync(outcome => outcome is { State: "Accepted", Delivery.State: "Merged" });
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
        Assert.Equal("SolveDelivery", held.NeedsYou);
    }

    [Fact]
    public async Task A_moved_repository_does_not_confuse_two_pull_requests()
    {
        var (stranger, merged) = await FinishAsync("ByFounder");
        await platform.GitHub.MergeAsync(merged);
        var (team, pull) = await FinishAsync("ByFounder");
        Assert.Equal(merged.Number, pull.Number);

        await team.MoveRepositoryAsync(Assert.Single(await stranger.ListRepositoriesAsync()).Url);

        var moved = await team.WaitForOutcomeAsync(outcome =>
            outcome.Delivery is { Problem: null, PullRequestUrl: { } url } && platform.GitHub.Find(url) != pull);
        Assert.Equal("Ready", moved.State);
        Assert.Equal("Open", moved.Delivery?.State);
        Assert.NotEqual(merged, platform.GitHub.Find(moved.Delivery!.PullRequestUrl!));
    }

    [Fact]
    public async Task A_renamed_repository_keeps_its_pull_request()
    {
        var (team, pull) = await FinishAsync("ByFounder");

        await team.MoveRepositoryAsync(platform.GitHub.Rename(pull));

        var found = await team.WaitForOutcomeAsync(outcome => outcome.Delivery is { Problem: null } delivery
            && delivery.PullRequestUrl?.Contains("-renamed", StringComparison.Ordinal) == true);
        Assert.Equal(pull, platform.GitHub.Find(found.Delivery!.PullRequestUrl!));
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

    [Fact]
    public async Task What_the_founder_decides_during_a_look_counts()
    {
        var (team, pull) = await FinishAsync("AfterReview", mergeableState: "blocked");
        pull.WhileLooking = async () =>
        {
            pull.WhileLooking = null;
            pull.MergeableState = "clean";
            (await team.AskForChangesAsync("Use commas")).EnsureSuccessStatusCode();
        };

        await WaitUntilAsync(() => pull.WhileLooking is null);
        await team.WaitForWorkerAsync();
        await Task.Delay(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);

        Assert.False(pull.IsMerged);
        Assert.Equal("WaitingForPlan", (await team.GetOutcomeAsync()).State);
    }

    [Fact]
    public async Task A_second_version_goes_to_the_same_pull_request()
    {
        var (team, pull) = await FinishAsync("ByFounder");
        var first = (await team.GetOutcomeAsync()).ResultCommit;
        (await team.AskForChangesAsync("Use commas")).EnsureSuccessStatusCode();

        var second = await BuildAsync(team, first);

        var delivered = await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.Commit == second);
        Assert.Equal(pull, platform.GitHub.Find(delivered.Delivery!.PullRequestUrl!));
        Assert.Null(delivered.Delivery.Problem);
    }

    [Fact]
    public async Task An_answer_that_got_lost_does_not_lead_to_a_second_pull_request()
    {
        platform.GitHub.LosesNextAnswer = true;

        var (team, _) = await FinishAsync("ByFounder");

        Assert.False(platform.GitHub.LosesNextAnswer);
        Assert.Equal(1, platform.GitHub.CountFor(Assert.Single(await team.ListRepositoriesAsync()).Url));
    }

    [Fact]
    public async Task A_repository_that_is_not_on_GitHub_gets_the_branch()
    {
        var path = platform.PathOf(await platform.CreateRepositoryAsync());
        var team = await CreateTeamAsync(new Uri(path).AbsoluteUri, "AfterReview");
        var commit = await BuildAsync(team);
        var offered = await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.Commit == commit);
        Assert.Equal("Open", offered.Delivery?.State);

        Directory.Move(path, $"{path}.away");
        var lost = await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.Problem is not null);
        Assert.StartsWith("Git could not fetch", lost.Delivery?.Problem, StringComparison.Ordinal);
        Directory.Move($"{path}.away", path);
        await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.Problem is null);

        await TestGit.RunAsync(path, "merge", "--quiet", offered.Delivery!.Branch);
        await team.WaitForOutcomeAsync(outcome => outcome is { State: "Accepted", Delivery.State: "Merged" });
    }

    /// <summary>Has a result built and reviewed, and returns the pull request Assembly opened for it.</summary>
    private async Task<(TestTeam Team, FakePullRequest Pull)> FinishAsync(
        string merging,
        string mergeableState = "clean")
    {
        platform.GitHub.NewState = mergeableState;
        var team = await CreateTeamAsync(await platform.CreateRepositoryAsync(), merging);
        await BuildAsync(team);
        var outcome = await team.WaitForOutcomeAsync(outcome => outcome.Delivery?.PullRequestUrl is not null);
        return (team, platform.GitHub.Find(outcome.Delivery!.PullRequestUrl!));
    }

    private Task<TestTeam> CreateTeamAsync(string repositoryUrl, string merging) =>
        TestTeam.CreateAsync(
            platform, ["Plan", "Assign"], new { startOfWork = "RightAway", merging }, repositoryUrl);

    /// <summary>Returns the commit that passed its review.</summary>
    private async Task<string> BuildAsync(TestTeam team, string? start = null)
    {
        var commit = await team.UseAsync<ISourceCode, string>(async sourceCode =>
            await platform.BuildAsync(sourceCode, Assert.Single(await team.ListRepositoriesAsync()), start));
        await team.FinishAsync(commit);
        await team.WaitForWorkerAsync();
        return commit;
    }

    /// <summary>Waits until Assembly saw the pull request again, and could have done something about it.</summary>
    private static Task WaitForLooksAsync(FakePullRequest pull)
    {
        var enough = pull.Looks + 2;
        return WaitUntilAsync(() => pull.Looks >= enough);
    }

    private static async Task WaitUntilAsync(Func<bool> isReached)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        while (!isReached())
        {
            Assert.True(DateTime.UtcNow < deadline, "It did not happen.");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }
}
