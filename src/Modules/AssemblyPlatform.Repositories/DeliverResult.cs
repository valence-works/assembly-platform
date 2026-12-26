using AssemblyPlatform.Organizations.Contracts;
using AssemblyPlatform.Work.Contracts;
using Microsoft.Extensions.Options;

namespace AssemblyPlatform.Repositories;

/// <summary>
/// Takes one reviewed result a step further. Safe to repeat at any point, because it looks at what is there
/// instead of remembering what it did.
/// </summary>
internal sealed class DeliverResult(
    IDeliveries deliveries,
    IOrganizationDirectory organizations,
    SourceCode sourceCode,
    GitHub gitHub,
    IOptions<RepositorySettings> settings)
{
    private const int MaximumTitleLength = 100;

    public async Task RunAsync(Guid outcomeId, CancellationToken cancellationToken)
    {
        if (await deliveries.FindAsync(outcomeId, cancellationToken) is not { } result)
        {
            return;
        }

        if (result.Delivery is not { } known)
        {
            // Before anything leaves, so that a rejection knows there may be something to take back.
            known = new Delivery($"assembly/{result.OutcomeId}", null, null, null, DeliveryState.Open, null);
            await deliveries.RecordAsync(outcomeId, known, cancellationToken);
        }

        Delivery delivery;
        try
        {
            delivery = await DeliverAsync(result, known, cancellationToken);
        }
        catch (RepositoryException exception)
        {
            delivery = known with { Problem = exception.Message, MayPass = false };
        }

        if (delivery != known)
        {
            await deliveries.RecordAsync(outcomeId, delivery, cancellationToken);
        }
    }

    private async Task<Delivery> DeliverAsync(
        ReviewedResult result,
        Delivery known,
        CancellationToken cancellationToken)
    {
        var repositories = await organizations.ListRepositoriesAsync(result.ProjectId, cancellationToken);
        var repository = repositories.Find(r => r.Id == result.RepositoryId)
            ?? throw new RepositoryException("The repository of this outcome is no longer part of the project.");
        var isOnGitHub = GitHubRepository.TryParse(repository.Url, out var name);
        if (isOnGitHub && !gitHub.IsConnected)
        {
            throw new RepositoryException("Assembly has no access to GitHub yet. Set GitHub:Token in its configuration.");
        }

        if (result.Goal == DeliveryGoal.Withdraw)
        {
            return isOnGitHub
                ? await WithdrawAsync(name!, known, cancellationToken)
                : known with { State = DeliveryState.Withdrawn, Problem = null, MayPass = false };
        }

        var isNew = known.Commit != result.Commit;
        if ((isNew || !isOnGitHub) && await sourceCode.IsMergedAsync(repository, result.Commit, cancellationToken))
        {
            return known with { Commit = result.Commit, State = DeliveryState.Merged, Problem = null, MayPass = false };
        }

        if (isNew)
        {
            await sourceCode.PushAsync(repository, result.Commit, known.Branch, cancellationToken);
            known = known with { Commit = result.Commit, PullRequestNumber = null };
        }

        // Without GitHub there is nothing Assembly could merge with, so the founder does it.
        return isOnGitHub
            ? await FollowPullRequestAsync(name!, result, known, cancellationToken)
            : known with { State = DeliveryState.Open, Problem = null, MayPass = false };
    }

    /// <summary>Also finds a pull request whose number got lost because Assembly stopped just after opening it.</summary>
    private async Task<Delivery> WithdrawAsync(
        GitHubRepository repository,
        Delivery known,
        CancellationToken cancellationToken)
    {
        var pullRequest = known.PullRequestNumber is { } number
            ? await gitHub.GetAsync(repository, number, cancellationToken)
            : await gitHub.FindOpenAsync(repository, known.Branch, cancellationToken);
        if (pullRequest?.Merged == true)
        {
            return known with { State = DeliveryState.Merged, Problem = null, MayPass = false };
        }

        if (pullRequest?.State == "open")
        {
            await gitHub.CloseAsync(repository, pullRequest.Number, cancellationToken);
        }

        return known with { State = DeliveryState.Withdrawn, Problem = null, MayPass = false };
    }

    private async Task<Delivery> FollowPullRequestAsync(
        GitHubRepository repository,
        ReviewedResult result,
        Delivery known,
        CancellationToken cancellationToken)
    {
        if (known.PullRequestNumber is not { } number)
        {
            return await OpenAsync(repository, result, known, cancellationToken);
        }

        var pullRequest = await gitHub.GetAsync(repository, number, cancellationToken);
        if (pullRequest.Merged == true)
        {
            return known with { State = DeliveryState.Merged, Problem = null, MayPass = false };
        }

        if (FindProblem(pullRequest, result) is { } problem)
        {
            var mayPass = IsSettling(pullRequest)
                && DateTimeOffset.UtcNow - pullRequest.UpdatedAt < settings.Value.CheckPatience;
            return known with { Problem = problem, MayPass = mayPass };
        }

        if (result.Goal != DeliveryGoal.Merge
            || !HasSettled(pullRequest)
            || !await IsStillWantedAsync(result, cancellationToken))
        {
            return known with { Problem = null, MayPass = false };
        }

        await gitHub.MergeAsync(repository, number, result.Commit, cancellationToken);
        return known with { State = DeliveryState.Merged, Problem = null, MayPass = false };
    }

    /// <summary>GitHub does not tell a check that failed from one that still runs.</summary>
    private static bool IsSettling(PullRequest pullRequest) =>
        pullRequest is { State: "open", MergeableState: not ("dirty" or "draft" or "behind") };

    /// <summary>GitHub calls a pull request clean as long as none of its checks has started.</summary>
    private bool HasSettled(PullRequest pullRequest) =>
        DateTimeOffset.UtcNow - pullRequest.UpdatedAt >= settings.Value.CheckInterval;

    /// <summary>
    /// Asked right before merging, because git and GitHub can take minutes. What the founder decides during the
    /// one call that follows comes too late.
    /// </summary>
    private async Task<bool> IsStillWantedAsync(ReviewedResult result, CancellationToken cancellationToken) =>
        await deliveries.FindAsync(result.OutcomeId, cancellationToken) is { } current
        && current.Goal == result.Goal
        && current.Commit == result.Commit;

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
            State = DeliveryState.Open,
            Problem = null,
            MayPass = false,
        };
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
            "draft" => "Somebody made the pull request a draft on GitHub.",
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
