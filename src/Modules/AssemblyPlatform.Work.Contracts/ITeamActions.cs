namespace AssemblyPlatform.Work.Contracts;

/// <summary>
/// The only way agents change anything. Every request is checked against the agent's role and kept,
/// whether it was accepted or refused. Two refusals are not kept: an unknown agent, and an id that
/// was already used for something else.
/// </summary>
public interface ITeamActions
{
    /// <summary>Splits an outcome into tasks.</summary>
    Task<ActionAnswer> PlanAsync(
        AgentRequest request,
        Guid outcomeId,
        IReadOnlyList<PlannedTask> tasks,
        CancellationToken cancellationToken);
}

/// <param name="Id">Picked by the caller. Sending the same request again returns the first answer.</param>
/// <param name="AgentId">Must come from the agent's own session, never from what the agent wrote.</param>
public sealed record AgentRequest(Guid Id, Guid AgentId);

/// <param name="Title">What has to be done.</param>
/// <param name="Check">How a reviewer can tell that it is done.</param>
public sealed record PlannedTask(string Title, string Check);

/// <param name="Refusal">Why nothing changed, or null when the request was accepted.</param>
public sealed record ActionAnswer(string? Refusal)
{
    public bool Accepted => Refusal is null;
}
