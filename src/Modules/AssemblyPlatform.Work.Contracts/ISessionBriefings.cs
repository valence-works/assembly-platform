namespace AssemblyPlatform.Work.Contracts;

/// <summary>What whoever runs the agents needs to know to put them to work.</summary>
public interface ISessionBriefings
{
    /// <summary>
    /// Every session an agent has to be at work on now, oldest first. One that is on this list while no agent
    /// runs for it was either just started or lost its agent in a restart.
    /// </summary>
    Task<List<ActiveSession>> ListActiveAsync(CancellationToken cancellationToken);

    /// <summary>Everything the record holds that the agent needs, or null when there is no such session.</summary>
    Task<SessionBriefing?> FindAsync(Guid sessionId, CancellationToken cancellationToken);
}

/// <param name="Id">The session.</param>
/// <param name="AgentId">The agent that has to do the work.</param>
/// <param name="Spent">What was reported so far, in dollars. A new start of the same session comes on top of it.</param>
public sealed record ActiveSession(Guid Id, Guid AgentId, decimal Spent);

/// <summary>What the record holds about a session, so that an agent that remembers nothing can do the work.</summary>
public sealed record SessionBriefing
{
    /// <summary>The agent that does the work.</summary>
    public required Guid AgentId { get; init; }

    public required SessionPurpose Purpose { get; init; }

    /// <summary>The task it is about, or null when that is the outcome as a whole.</summary>
    public required Guid? TaskId { get; init; }

    public required Guid OutcomeId { get; init; }
    public required Guid ProjectId { get; init; }

    /// <summary>What the founder asked for.</summary>
    public required string Statement { get; init; }

    /// <summary>Where the work happens, or null when no plan has decided that yet.</summary>
    public required Guid? RepositoryId { get; init; }

    /// <summary>The newest approved version of the whole. Null before the first one.</summary>
    public required string? StartCommit { get; init; }

    /// <summary>How far the lead may raise the cap of a task, in dollars. Null when only the founder may.</summary>
    public required decimal? LeadMayRaiseCapTo { get; init; }

    /// <summary>All tasks of the outcome, in order.</summary>
    public required IReadOnlyList<BriefedTask> Tasks { get; init; }

    /// <summary>The plan the founder wants changed. Null when there is none, or a newer plan replaced it.</summary>
    public required OutcomePlan? PlanToChange { get; init; }

    /// <summary>What the founder wrote with decisions about this outcome, oldest first.</summary>
    public required IReadOnlyList<BriefedDecision> FounderWords { get; init; }

    /// <summary>What agents asked the founder about this outcome, oldest first.</summary>
    public required IReadOnlyList<BriefedQuestion> Questions { get; init; }

    /// <summary>Work in the same project that is not closed yet.</summary>
    public required IReadOnlyList<BriefedOutcome> OtherOutcomes { get; init; }
}

/// <param name="Kind">What the founder decided, such as "ChangePlan".</param>
/// <param name="TaskId">The task it was about, or null when that was the outcome as a whole.</param>
/// <param name="Words">What the founder wrote with it.</param>
public sealed record BriefedDecision(string Kind, Guid? TaskId, string Words);

/// <param name="Id">The task.</param>
/// <param name="Title">What has to be done.</param>
/// <param name="Check">How a reviewer can tell that it is done.</param>
/// <param name="Cap">What agents may spend on it together, in dollars.</param>
/// <param name="Spent">What they spent so far.</param>
/// <param name="AgentId">Who has it, or null when nobody does.</param>
/// <param name="HadItBefore">Whom it was handed to earlier, until that was taken back.</param>
/// <param name="IsAccepted">Whether that agent took it over.</param>
/// <param name="Versions">Everything that was submitted for it, oldest first.</param>
public sealed record BriefedTask(
    Guid Id,
    string Title,
    string Check,
    decimal Cap,
    decimal Spent,
    Guid? AgentId,
    IReadOnlyList<Guid> HadItBefore,
    bool IsAccepted,
    IReadOnlyList<BriefedVersion> Versions);

/// <param name="Commit">The full commit hash.</param>
/// <param name="Summary">What the builder wrote about it.</param>
/// <param name="IsApproved">Whether it passed its review.</param>
/// <param name="Findings">What reviewers found wrong with it.</param>
public sealed record BriefedVersion(
    string Commit,
    string Summary,
    bool IsApproved,
    IReadOnlyList<string> Findings);

/// <param name="Text">What an agent asked.</param>
/// <param name="Answer">What the founder answered, or null when there is no answer yet.</param>
public sealed record BriefedQuestion(string Text, string? Answer);

/// <param name="Id">The outcome.</param>
/// <param name="Statement">What the founder asked for.</param>
public sealed record BriefedOutcome(Guid Id, string Statement);

/// <summary>Stored by name, so renaming one needs a migration.</summary>
public enum SessionPurpose
{
    Plan,
    Assign,
    Build,
    Review,
    RaiseCap,
}
