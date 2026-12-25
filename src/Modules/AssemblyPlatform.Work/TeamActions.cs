using System.Text.Json;
using AssemblyPlatform.Authority.Contracts;
using AssemblyPlatform.Data;
using AssemblyPlatform.Work.Contracts;

namespace AssemblyPlatform.Work;

internal sealed class TeamActions(WorkDbContext database, AgentRequests requests, Assignments assignments) : ITeamActions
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
