using AssemblyPlatform.Organizations.Contracts;
using AssemblyPlatform.Work.Contracts;

namespace AssemblyPlatform.Repositories;

/// <summary>
/// Takes one reviewed result a step further. Safe to repeat at any point, because it looks at what is there
/// instead of remembering what it did.
/// </summary>
internal sealed class DeliverResult(
    IDeliveries deliveries,
    IOrganizationDirectory organizations,
    SourceCode sourceCode,
    GitHub gitHub)
{
    private const int MaximumTitleLength = 100;

    public async Task RunAsync(ReviewedResult result, CancellationToken cancellationToken)
    {
        var known = result.Delivery
            ?? new Delivery($"assembly/{result.OutcomeId}", null, null, null, DeliveryState.Open, null);
        Delivery delivery;
        try
        {
            delivery = await DeliverAsync(result, known, cancellationToken);
        }
        catch (DeliveryException exception)
        {
            delivery = known with { Problem = exception.Message };
        }

        if (delivery != result.Delivery)
        {
            await deliveries.RecordAsync(result.OutcomeId, delivery, cancellationToken);
        }
    }

    private async Task<Delivery> DeliverAsync(
        ReviewedResult result,
        Delivery known,
        CancellationToken cancellationToken)
    {
        var repositories = await organizations.ListRepositoriesAsync(result.ProjectId, cancellationToken);
        var repository = repositories.Find(r => r.Id == result.RepositoryId)
            ?? throw new DeliveryException("The repository of this outcome is no longer part of the project.");
        var isOnGitHub = GitHubRepository.TryParse(repository.Url, out var name);
        if (isOnGitHub && !gitHub.IsConnected)
        {
            throw new DeliveryException("Assembly has no access to GitHub yet. Set GitHub:Token in its configuration.");
        }

        if (result.Goal != DeliveryGoal.Withdraw && known.Commit != result.Commit)
        {
            await sourceCode.PushAsync(repository, result.Commit, known.Branch, cancellationToken);
            known = known with { Commit = result.Commit, PullRequestNumber = null };
        }

        return isOnGitHub
            ? await FollowPullRequestAsync(name!, result, known, cancellationToken)
            : await FollowBranchAsync(repository, result, known, cancellationToken);
    }

    /// <summary>Without GitHub there is nothing Assembly could merge with, so the founder does it.</summary>
    private async Task<Delivery> FollowBranchAsync(
        ProjectRepository repository,
        ReviewedResult result,
        Delivery known,
        CancellationToken cancellationToken)
    {
        var isMerged = await sourceCode.IsMergedAsync(repository, result.Commit, cancellationToken);
        return known with { State = FindState(isMerged, result.Goal), Problem = null };
    }

    private async Task<Delivery> FollowPullRequestAsync(
        GitHubRepository repository,
        ReviewedResult result,
        Delivery known,
        CancellationToken cancellationToken)
    {
        if (known.PullRequestNumber is not { } number)
        {
            return result.Goal == DeliveryGoal.Withdraw
                ? known with { State = DeliveryState.Withdrawn, Problem = null }
                : await OpenAsync(repository, result, known, cancellationToken);
        }

        var pullRequest = await gitHub.GetAsync(repository, number, cancellationToken);
        var isMerged = pullRequest.Merged == true;
        if (!isMerged && result.Goal == DeliveryGoal.Withdraw && pullRequest.State == "open")
        {
            await gitHub.CloseAsync(repository, pullRequest.Number, cancellationToken);
        }

        var problem = isMerged || result.Goal == DeliveryGoal.Withdraw ? null : FindProblem(pullRequest, result);
        if (!isMerged && result.Goal == DeliveryGoal.Merge && problem is null)
        {
            await gitHub.MergeAsync(repository, pullRequest.Number, result.Commit, cancellationToken);
            isMerged = true;
        }

        return known with { State = FindState(isMerged, result.Goal), Problem = problem };
    }

    /// <summary>Merging waits for the next time, so that the checks of the repository get a chance to start.</summary>
    private async Task<Delivery> OpenAsync(
        GitHubRepository repository,
        ReviewedResult result,
        Delivery known,
        CancellationToken cancellationToken)
    {
        var pullRequest = await gitHub.FindOpenAsync(repository, known.Branch, cancellationToken)
            ?? await gitHub.OpenAsync(
                repository, WriteTitle(result), WriteBody(result), known.Branch, cancellationToken);
        return known with
        {
            PullRequestNumber = pullRequest.Number,
            PullRequestUrl = pullRequest.HtmlUrl,
            Problem = null,
        };
    }

    private static DeliveryState FindState(bool isMerged, DeliveryGoal goal)
    {
        if (isMerged)
        {
            return DeliveryState.Merged;
        }

        return goal == DeliveryGoal.Withdraw ? DeliveryState.Withdrawn : DeliveryState.Open;
    }

    /// <summary>
    /// Assembly merges only what was reviewed and what GitHub calls clean, which means that every check passed.
    /// </summary>
    private static string? FindProblem(PullRequest pullRequest, ReviewedResult result)
    {
        if (pullRequest.State != "open")
        {
            return "The pull request was closed on GitHub without merging it. Reopen it there to go on.";
        }

        if (pullRequest.Head.Sha != result.Commit)
        {
            return "Somebody changed the branch on GitHub after the review. Take that change out, or merge it yourself.";
        }

        return pullRequest.MergeableState switch
        {
            "dirty" => "The result conflicts with newer code in the repository.",
            _ when result.Goal != DeliveryGoal.Merge => null,
            "clean" or "has_hooks" => null,
            "behind" => "The branch has to be brought up to date with the repository before it can be merged.",
            "unstable" or "blocked" => "GitHub does not allow merging yet, or a check has not passed.",
            _ => "GitHub is still finding out whether this can be merged.",
        };
    }

    private static string WriteTitle(ReviewedResult result)
    {
        var firstLine = result.Statement.Split('\n')[0].Trim();
        return firstLine.Length > MaximumTitleLength ? $"{firstLine[..(MaximumTitleLength - 1)]}…" : firstLine;
    }

    private static string WriteBody(ReviewedResult result) =>
        $"""
        {result.Statement}

        ---
        Built and reviewed by agents in Assembly. The version that passed its review is {result.Commit}.
        """;
}
