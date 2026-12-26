using AssemblyPlatform.Data;
using AssemblyPlatform.Work.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal sealed class SessionActions(
    WorkDbContext database,
    DatabaseTransaction transaction,
    TeamActions team) : ISessionActions
{
    private const string NoTask = "This session is not about a task.";

    public Task<ActionAnswer> PlanAsync(
        SessionRequest request,
        IReadOnlyList<PlannedTask> tasks,
        CancellationToken cancellationToken) =>
        ActAsync(
            request,
            (agent, session) => team.PlanAsync(agent, session.OutcomeId, tasks, cancellationToken),
            cancellationToken);

    public Task<ActionAnswer> AssignAsync(
        SessionRequest request,
        Guid taskId,
        Guid agentId,
        CancellationToken cancellationToken) =>
        ActAsync(
            request,
            (agent, session) => team.AssignAsync(agent, session.OutcomeId, taskId, agentId, cancellationToken),
            cancellationToken);

    public Task<ActionAnswer> AcceptAssignmentAsync(SessionRequest request, CancellationToken cancellationToken) =>
        ActOnTaskAsync(
            request,
            (agent, session, taskId) =>
                team.AcceptAssignmentAsync(agent, session.OutcomeId, taskId, cancellationToken),
            cancellationToken);

    public Task<ActionAnswer> SubmitAsync(
        SessionRequest request,
        string commit,
        string summary,
        CancellationToken cancellationToken) =>
        ActOnTaskAsync(
            request,
            (agent, session, taskId) =>
                team.SubmitAsync(agent, new(session.OutcomeId, taskId, commit), summary, cancellationToken),
            cancellationToken);

    public Task<ActionAnswer> ReportFindingAsync(
        SessionRequest request,
        string commit,
        string finding,
        CancellationToken cancellationToken) =>
        ActOnTaskAsync(
            request,
            (agent, session, taskId) =>
                team.ReportFindingAsync(agent, new(session.OutcomeId, taskId, commit), finding, cancellationToken),
            cancellationToken);

    public Task<ActionAnswer> ApproveReviewAsync(
        SessionRequest request,
        string commit,
        string approval,
        CancellationToken cancellationToken) =>
        ActOnTaskAsync(
            request,
            (agent, session, taskId) =>
                team.ApproveReviewAsync(agent, new(session.OutcomeId, taskId, commit), approval, cancellationToken),
            cancellationToken);

    public Task<ActionAnswer> RaiseCapAsync(
        SessionRequest request,
        Guid taskId,
        decimal cap,
        CancellationToken cancellationToken) =>
        ActAsync(
            request,
            (agent, session) => team.RaiseCapAsync(agent, session.OutcomeId, taskId, cap, cancellationToken),
            cancellationToken);

    public Task<ActionAnswer> AskFounderAsync(
        SessionRequest request,
        string question,
        CancellationToken cancellationToken) =>
        ActAsync(
            request,
            (agent, session) => team.AskFounderAsync(agent, session.OutcomeId, question, cancellationToken),
            cancellationToken);

    private Task<ActionAnswer> ActOnTaskAsync(
        SessionRequest request,
        Func<AgentRequest, Session, Guid, Task<ActionAnswer>> action,
        CancellationToken cancellationToken) =>
        ActAsync(
            request,
            (agent, session) => session.TaskId is { } taskId
                ? action(agent, session, taskId)
                : Task.FromResult(new ActionAnswer(NoTask)),
            cancellationToken);

    /// <summary>
    /// Holds the lock on the outcome from checking the session until the change is saved, so a session cannot
    /// end in between. Locks the request first, as every agent request does.
    /// </summary>
    private Task<ActionAnswer> ActAsync(
        SessionRequest request,
        Func<AgentRequest, Session, Task<ActionAnswer>> action,
        CancellationToken cancellationToken) =>
        transaction.RunExclusiveAsync(
            request.Id,
            async () =>
            {
                var session = await FindAsync(request.SessionId, cancellationToken);
                if (session is null)
                {
                    return new ActionAnswer("There is no such session.");
                }

                await transaction.LockAsync(session.OutcomeId, cancellationToken);
                session = await FindAsync(request.SessionId, cancellationToken);
                return session!.State == SessionState.Active
                    && !await IsPausedAsync(session.OutcomeId, cancellationToken)
                    ? await action(new AgentRequest(request.Id, session.AgentId), session)
                    : new ActionAnswer("This session has ended. Stop working.");
            },
            cancellationToken);

    private async Task<bool> IsPausedAsync(Guid outcomeId, CancellationToken cancellationToken)
    {
        var organizationId = await database.Outcomes
            .Where(outcome => outcome.Id == outcomeId)
            .Select(outcome => outcome.OrganizationId)
            .SingleAsync(cancellationToken);
        return await database.IsPausedAsync(organizationId, cancellationToken);
    }

    private Task<Session?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        database.Sessions.AsNoTracking().SingleOrDefaultAsync(session => session.Id == id, cancellationToken);
}
