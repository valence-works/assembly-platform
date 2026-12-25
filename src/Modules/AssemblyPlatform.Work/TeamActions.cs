using System.Text.Json;
using AssemblyPlatform.Authority.Contracts;
using AssemblyPlatform.Data;
using AssemblyPlatform.Work.Contracts;

namespace AssemblyPlatform.Work;

internal sealed class TeamActions(
    WorkDbContext database,
    AgentRequests requests,
    Assignments assignments,
    Submissions submissions) : ITeamActions
{
    private const int MaximumTasks = 20;

    public Task<ActionAnswer> PlanAsync(
        AgentRequest request,
        Guid outcomeId,
        IReadOnlyList<PlannedTask> tasks,
        CancellationToken cancellationToken) =>
        requests.AnswerAsync(
            request,
            new AgentAction(ActionKind.Plan, Permission.Plan, outcomeId, JsonSerializer.Serialize(tasks)),
            outcome => Task.FromResult(Plan(outcome, tasks)),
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
                JsonSerializer.Serialize(new { taskId, agentId })),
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
                JsonSerializer.Serialize(new { taskId })),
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
            _ => submissions.ApproveAsync(version, request.AgentId, approval.Trim(), cancellationToken),
            cancellationToken);

    private static AgentAction OnVersion(ActionKind kind, Permission needs, TaskVersion version, string text) =>
        new(kind, needs, version.OutcomeId, JsonSerializer.Serialize(new { version.TaskId, version.Commit, text }));

    private string? Plan(Outcome outcome, IReadOnlyList<PlannedTask> tasks)
    {
        if (tasks.Count is 0 or > MaximumTasks)
        {
            return $"A plan has 1 to {MaximumTasks} tasks.";
        }

        if (!tasks.All(IsComplete))
        {
            return $"Each task needs a title of at most {OutcomeTask.MaximumTitleLength} characters "
                + $"and a check of at most {OutcomeTask.MaximumCheckLength}.";
        }

        if (!outcome.TryPlan())
        {
            return "This outcome is not waiting for a plan.";
        }

        database.AddRange(tasks.Select((task, index) => new OutcomeTask
        {
            Id = Guid.NewGuid(),
            OutcomeId = outcome.Id,
            Position = index + 1,
            Title = task.Title.Trim(),
            Check = task.Check.Trim(),
        }));
        return null;
    }

    private static bool IsComplete(PlannedTask task) =>
        TextColumn.Accepts(task.Title.Trim(), OutcomeTask.MaximumTitleLength)
        && TextColumn.Accepts(task.Check.Trim(), OutcomeTask.MaximumCheckLength);
}
