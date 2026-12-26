using System.Text.Json;
using AssemblyPlatform.Authority.Contracts;
using AssemblyPlatform.Work.Contracts;

namespace AssemblyPlatform.Work;

/// <summary>
/// Everything an agent can do, once its session is known. Every request is checked against the agent's role and kept,
/// whether it was accepted or refused. Three refusals are not kept: an unknown agent, an id that was
/// already used for something else, and a request that is too large.
/// </summary>
#pragma warning disable S107 // One entry point for everything an agent can do. The parts below do the work.
internal sealed class TeamActions(
#pragma warning restore S107
    AgentRequests requests,
    Plans plans,
    Assignments assignments,
    Submissions submissions,
    Questions questions,
    Interventions interventions)
{
    public Task<ActionAnswer> PlanAsync(
        AgentRequest request,
        Guid outcomeId,
        IReadOnlyList<PlannedTask> tasks,
        CancellationToken cancellationToken) =>
        requests.AnswerAsync(
            request,
            new AgentAction(ActionKind.Plan, Permission.Plan, outcomeId, JsonSerializer.Serialize(tasks))
            {
                Text = string.Join('\n', tasks.Select(task => task.Title)),
            },
            outcome => plans.AddAsync(outcome, tasks, cancellationToken),
            cancellationToken);

    public Task<ActionAnswer> AssignAsync(
        AgentRequest request,
        Guid outcomeId,
        Guid taskId,
        Guid agentId,
        CancellationToken cancellationToken) =>
        requests.AnswerAsync(
            request,
            new AgentAction(
                ActionKind.Assign,
                Permission.Assign,
                outcomeId,
                JsonSerializer.Serialize(new { taskId, agentId }),
                taskId),
            outcome => assignments.OfferAsync(outcome, taskId, request.AgentId, agentId, cancellationToken),
            cancellationToken);

    public Task<ActionAnswer> AcceptAssignmentAsync(
        AgentRequest request,
        Guid outcomeId,
        Guid taskId,
        CancellationToken cancellationToken) =>
        requests.AnswerAsync(
            request,
            new AgentAction(
                ActionKind.AcceptAssignment,
                Permission.Submit,
                outcomeId,
                JsonSerializer.Serialize(new { taskId }),
                taskId),
            outcome => assignments.AcceptAsync(outcome, taskId, request.AgentId, cancellationToken),
            cancellationToken);

    public Task<ActionAnswer> SubmitAsync(
        AgentRequest request,
        TaskVersion version,
        string summary,
        CancellationToken cancellationToken) =>
        requests.AnswerAsync(
            request,
            OnVersion(ActionKind.Submit, Permission.Submit, version, summary),
            _ => submissions.SubmitAsync(version, request.AgentId, summary.Trim(), cancellationToken),
            cancellationToken);

    public Task<ActionAnswer> ReportFindingAsync(
        AgentRequest request,
        TaskVersion version,
        string finding,
        CancellationToken cancellationToken) =>
        requests.AnswerAsync(
            request,
            OnVersion(ActionKind.ReportFinding, Permission.ReportFinding, version, finding),
            _ => submissions.ReportFindingAsync(version, request.AgentId, finding.Trim(), cancellationToken),
            cancellationToken);

    public Task<ActionAnswer> ApproveReviewAsync(
        AgentRequest request,
        TaskVersion version,
        string approval,
        CancellationToken cancellationToken) =>
        requests.AnswerAsync(
            request,
            OnVersion(ActionKind.ApproveReview, Permission.ApproveReview, version, approval),
            outcome =>
                submissions.ApproveAsync(outcome, version, request.AgentId, approval.Trim(), cancellationToken),
            cancellationToken);

    /// <summary>Whoever may hand out tasks may also raise what they cost, up to the founder's limit.</summary>
    public Task<ActionAnswer> RaiseCapAsync(
        AgentRequest request,
        Guid outcomeId,
        Guid taskId,
        decimal cap,
        CancellationToken cancellationToken) =>
        requests.AnswerAsync(
            request,
            new AgentAction(
                ActionKind.RaiseCap,
                Permission.Assign,
                outcomeId,
                JsonSerializer.Serialize(new { taskId, cap }),
                taskId,
                History.Money(cap)),
            async outcome => cap > (outcome.Rules.LeadMayRaiseCapTo ?? 0)
                ? "Only the founder may raise the cap that far."
                : await interventions.RaiseCapAsync(outcome, taskId, cap, cancellationToken),
            cancellationToken);

    public Task<ActionAnswer> AskFounderAsync(
        AgentRequest request,
        Guid outcomeId,
        string question,
        CancellationToken cancellationToken) =>
        requests.AnswerAsync(
            request,
            new AgentAction(ActionKind.AskFounder, Permission.AskFounder, outcomeId, JsonSerializer.Serialize(new { question }))
            {
                Text = question.Trim(),
            },
            outcome => questions.AskAsync(outcome, request.AgentId, question.Trim(), cancellationToken),
            cancellationToken);

    private static AgentAction OnVersion(ActionKind kind, Permission needs, TaskVersion version, string text) =>
        new(
            kind,
            needs,
            version.OutcomeId,
            JsonSerializer.Serialize(new { version.TaskId, version.Commit, text }),
            version.TaskId,
            text.Trim());
}
