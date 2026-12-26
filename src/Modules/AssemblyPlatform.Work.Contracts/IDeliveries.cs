namespace AssemblyPlatform.Work.Contracts;

/// <summary>Brings reviewed results to the repository they are for.</summary>
public interface IDeliveries
{
    /// <summary>Everything that is not where the founder wants it yet, except in organizations that are paused.</summary>
    Task<List<ReviewedResult>> ListAsync(CancellationToken cancellationToken);

    /// <summary>As it is right now, because the founder may have changed it. Null when there is nothing left to do.</summary>
    Task<ReviewedResult?> FindAsync(Guid outcomeId, CancellationToken cancellationToken);

    /// <summary>Keeps how far it is. Once merged, whatever waited for this outcome starts.</summary>
    Task RecordAsync(Guid outcomeId, Delivery delivery, CancellationToken cancellationToken);
}

/// <param name="OutcomeId">What the result is of.</param>
/// <param name="ProjectId">The project of the outcome.</param>
/// <param name="RepositoryId">Where the result belongs.</param>
/// <param name="Statement">What the founder asked for.</param>
/// <param name="Commit">The version that passed its review.</param>
/// <param name="Goal">What the founder wants to happen with it.</param>
/// <param name="Delivery">How far it is, or null when nothing happened yet.</param>
public sealed record ReviewedResult(
    Guid OutcomeId,
    Guid ProjectId,
    Guid RepositoryId,
    string Statement,
    string Commit,
    DeliveryGoal Goal,
    Delivery? Delivery);

public enum DeliveryGoal
{
    /// <summary>Put it ready for the founder, who merges it.</summary>
    Offer,
    Merge,

    /// <summary>The founder rejected it.</summary>
    Withdraw,
}

/// <param name="Branch">Where the result is.</param>
/// <param name="Commit">The version that is there now, or null when it did not get there yet.</param>
/// <param name="PullRequestNumber">Null when there is none, such as when the repository is not on GitHub.</param>
/// <param name="PullRequestUrl">Where the founder sees it.</param>
/// <param name="State">Whether it is merged.</param>
/// <param name="Problem">What keeps it from going on, for the founder to read. Null when nothing does.</param>
/// <param name="MayPass">Whether the problem may go away by itself, such as a check that still runs.</param>
public sealed record Delivery(
    string Branch,
    string? Commit,
    int? PullRequestNumber,
    string? PullRequestUrl,
    DeliveryState State,
    string? Problem,
    bool MayPass = false);

/// <summary>Stored by name, so renaming one needs a migration.</summary>
public enum DeliveryState
{
    Open,
    Merged,
    Withdrawn,
}
