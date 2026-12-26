namespace AssemblyPlatform.Work.Contracts;

/// <summary>
/// The only way agents change anything. The session says which agent asks and what it works on, so an agent
/// cannot speak for another one. A session that ended is refused, also when its agent does not know that yet.
/// </summary>
public interface ISessionActions
{
    /// <summary>Splits the outcome into tasks, which are worked on in the given order.</summary>
    Task<ActionAnswer> PlanAsync(SessionRequest request, OutcomePlan plan, CancellationToken cancellationToken);

    /// <summary>Offers a task to an agent. Until that agent accepts, the task can still be offered to another.</summary>
    Task<ActionAnswer> AssignAsync(
        SessionRequest request,
        Guid taskId,
        Guid agentId,
        CancellationToken cancellationToken);

    /// <summary>Takes over the task of this session.</summary>
    Task<ActionAnswer> AcceptAssignmentAsync(SessionRequest request, CancellationToken cancellationToken);

    /// <summary>Hands in a version of the task of this session for review.</summary>
    Task<ActionAnswer> SubmitAsync(
        SessionRequest request,
        string commit,
        string summary,
        CancellationToken cancellationToken);

    /// <summary>Sends a version back with a problem that has to be fixed.</summary>
    Task<ActionAnswer> ReportFindingAsync(
        SessionRequest request,
        string commit,
        string finding,
        CancellationToken cancellationToken);

    /// <summary>Approves a version, and says what was checked.</summary>
    Task<ActionAnswer> ApproveReviewAsync(
        SessionRequest request,
        string commit,
        string approval,
        CancellationToken cancellationToken);

    /// <summary>Raises the spending cap of a task, in dollars, as far as the founder's rules allow.</summary>
    Task<ActionAnswer> RaiseCapAsync(
        SessionRequest request,
        Guid taskId,
        decimal cap,
        CancellationToken cancellationToken);

    /// <summary>Asks something only the founder can answer.</summary>
    Task<ActionAnswer> AskFounderAsync(SessionRequest request, string question, CancellationToken cancellationToken);
}

/// <param name="Id">Picked by the caller. Sending the same request again in the same session returns the first answer.</param>
/// <param name="SessionId">Must come from how the agent signed in, never from what it wrote.</param>
public sealed record SessionRequest(Guid Id, Guid SessionId);

/// <param name="Tasks">What has to be done, in this order.</param>
/// <param name="RepositoryId">Where the work happens. May be left out when the project has one repository.</param>
/// <param name="WaitFor">Another outcome of the project that has to be done first, or null.</param>
public sealed record OutcomePlan(
    IReadOnlyList<PlannedTask> Tasks,
    Guid? RepositoryId = null,
    WaitFor? WaitFor = null);

/// <param name="OutcomeId">The outcome that has to be done first.</param>
/// <param name="Reason">Why, for the founder to read.</param>
public sealed record WaitFor(Guid OutcomeId, string Reason);

/// <param name="Title">What has to be done.</param>
/// <param name="Check">How a reviewer can tell that it is done.</param>
public sealed record PlannedTask(string Title, string Check);

/// <param name="Refusal">Why nothing changed, or null when the request was accepted.</param>
public sealed record ActionAnswer(string? Refusal)
{
    public bool Accepted => Refusal is null;
}
