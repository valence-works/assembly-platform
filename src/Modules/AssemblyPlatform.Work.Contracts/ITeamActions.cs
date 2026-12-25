namespace AssemblyPlatform.Work.Contracts;

/// <summary>
/// The only way agents change anything. Every request is checked against the agent's role and kept,
/// whether it was accepted or refused. Three refusals are not kept: an unknown agent, an id that was
/// already used for something else, and a request that is too large.
/// </summary>
public interface ITeamActions
{
    /// <summary>Splits an outcome into tasks.</summary>
    Task<ActionAnswer> PlanAsync(
        AgentRequest request,
        Guid outcomeId,
        IReadOnlyList<PlannedTask> tasks,
        CancellationToken cancellationToken);

    /// <summary>Offers a task to an agent. Until that agent accepts, the task can still be offered to another.</summary>
    Task<ActionAnswer> AssignAsync(
        AgentRequest request,
        Guid outcomeId,
        Guid taskId,
        Guid agentId,
        CancellationToken cancellationToken);

    /// <summary>Takes over a task that was offered to the agent making the request.</summary>
    Task<ActionAnswer> AcceptAssignmentAsync(
        AgentRequest request,
        Guid outcomeId,
        Guid taskId,
        CancellationToken cancellationToken);

    /// <summary>Hands in a version of a task for review. Only the agent that holds the task can do this.</summary>
    Task<ActionAnswer> SubmitAsync(
        AgentRequest request,
        TaskVersion version,
        string summary,
        CancellationToken cancellationToken);

    /// <summary>Sends the latest version of a task back with a problem that has to be fixed.</summary>
    Task<ActionAnswer> ReportFindingAsync(
        AgentRequest request,
        TaskVersion version,
        string finding,
        CancellationToken cancellationToken);

    /// <summary>Approves the latest version of a task, and says what was checked.</summary>
    Task<ActionAnswer> ApproveReviewAsync(
        AgentRequest request,
        TaskVersion version,
        string approval,
        CancellationToken cancellationToken);

    /// <summary>Asks something only the founder can answer. An outcome has one open question at a time.</summary>
    Task<ActionAnswer> AskFounderAsync(
        AgentRequest request,
        Guid outcomeId,
        string question,
        CancellationToken cancellationToken);
}

/// <param name="Id">Picked by the caller. Sending the same request again returns the first answer.</param>
/// <param name="AgentId">Must come from the agent's own session, never from what the agent wrote.</param>
public sealed record AgentRequest(Guid Id, Guid AgentId);

/// <param name="Title">What has to be done.</param>
/// <param name="Check">How a reviewer can tell that it is done.</param>
public sealed record PlannedTask(string Title, string Check);

/// <summary>One exact version of a task. What is said about it never counts for another commit.</summary>
/// <param name="OutcomeId">The outcome the task belongs to.</param>
/// <param name="TaskId">The task.</param>
/// <param name="Commit">The full commit hash.</param>
public sealed record TaskVersion(Guid OutcomeId, Guid TaskId, string Commit);

/// <param name="Refusal">Why nothing changed, or null when the request was accepted.</param>
public sealed record ActionAnswer(string? Refusal)
{
    public bool Accepted => Refusal is null;
}
