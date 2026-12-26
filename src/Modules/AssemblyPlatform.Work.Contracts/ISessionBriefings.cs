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

/// <param name="AgentId">The agent that does the work.</param>
/// <param name="Purpose">What the agent is asked to do.</param>
/// <param name="OutcomeId">The outcome it works on.</param>
/// <param name="ProjectId">The project of that outcome.</param>
/// <param name="TaskId">The task it is about, or null when that is the outcome as a whole.</param>
/// <param name="Statement">What the founder asked for.</param>
/// <param name="RepositoryId">Where the work happens, or null when no plan has decided that yet.</param>
/// <param name="StartCommit">The newest approved version of the whole. Null before the first one.</param>
/// <param name="Tasks">All tasks of the outcome, in order.</param>
/// <param name="FounderWords">What the founder wrote with decisions about this outcome, oldest first.</param>
/// <param name="Questions">What agents asked the founder about this outcome and what the founder answered.</param>
/// <param name="OtherOutcomes">Work in the same project that is not closed yet.</param>
public sealed record SessionBriefing(
    Guid AgentId,
    SessionPurpose Purpose,
    Guid OutcomeId,
    Guid ProjectId,
    Guid? TaskId,
    string Statement,
    Guid? RepositoryId,
    string? StartCommit,
    IReadOnlyList<BriefedTask> Tasks,
    IReadOnlyList<string> FounderWords,
    IReadOnlyList<BriefedQuestion> Questions,
    IReadOnlyList<BriefedOutcome> OtherOutcomes);

/// <param name="Id">The task.</param>
/// <param name="Title">What has to be done.</param>
/// <param name="Check">How a reviewer can tell that it is done.</param>
/// <param name="Cap">What agents may spend on it together, in dollars.</param>
/// <param name="Spent">What they spent so far.</param>
/// <param name="AgentId">Who has it, or null when nobody does.</param>
/// <param name="IsAccepted">Whether that agent took it over.</param>
/// <param name="Versions">Everything that was submitted for it, oldest first.</param>
public sealed record BriefedTask(
    Guid Id,
    string Title,
    string Check,
    decimal Cap,
    decimal Spent,
    Guid? AgentId,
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
/// <param name="Answer">What the founder answered.</param>
public sealed record BriefedQuestion(string Text, string Answer);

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
