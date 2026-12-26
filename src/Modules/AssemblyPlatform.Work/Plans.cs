using AssemblyPlatform.Data;
using AssemblyPlatform.Work.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal sealed class Plans(WorkDbContext database, PlanPlacement placement)
{
    private const int MaximumTasks = 20;

    /// <summary>
    /// Adds tasks to an outcome. After the founder asked for changes they come on top of the finished ones.
    /// Returns why it refuses, or null when it is done.
    /// </summary>
    public async Task<string?> AddAsync(
        Outcome outcome,
        OutcomePlan plan,
        CancellationToken cancellationToken)
    {
        var tasks = plan.Tasks;
        if (RefuseTasks(tasks) is { } problem)
        {
            return problem;
        }

        if (outcome.State != OutcomeState.WaitingForPlan)
        {
            return "This outcome is not waiting for a plan.";
        }

        var repositoryId = await placement.FindRepositoryAsync(outcome, plan.RepositoryId, cancellationToken);
        if (repositoryId is null)
        {
            return "Name one of the repositories of this project.";
        }

        var wait = plan.WaitFor is { } asked ? new Wait(asked.OutcomeId, asked.Reason.Trim()) : null;
        if (wait is not null && await placement.RefuseWaitAsync(outcome, wait, cancellationToken) is { } refusal)
        {
            return refusal;
        }

        var last = await database.Tasks
            .Where(task => task.OutcomeId == outcome.Id)
            .MaxAsync(task => (int?)task.Position, cancellationToken) ?? 0;
        if (last > 0 && repositoryId != outcome.RepositoryId)
        {
            return "The finished tasks of this outcome are in another repository.";
        }

        outcome.Plan(repositoryId.Value, wait);
        database.AddRange(tasks.Select((task, index) => new OutcomeTask
        {
            Id = Guid.NewGuid(),
            OutcomeId = outcome.Id,
            Position = last + index + 1,
            Title = task.Title.Trim(),
            Check = task.Check.Trim(),
            Cap = outcome.Rules.SpendingCap,
        }));
        return null;
    }

    private static string? RefuseTasks(IReadOnlyList<PlannedTask> tasks)
    {
        if (tasks.Count is 0 or > MaximumTasks)
        {
            return $"A plan has 1 to {MaximumTasks} tasks.";
        }

        return tasks.All(IsComplete)
            ? null
            : $"Each task needs a title of at most {OutcomeTask.MaximumTitleLength} characters "
                + $"and a check of at most {OutcomeTask.MaximumCheckLength}.";
    }

    private static bool IsComplete(PlannedTask task) =>
        TextColumn.Accepts(task.Title.Trim(), OutcomeTask.MaximumTitleLength)
        && TextColumn.Accepts(task.Check.Trim(), OutcomeTask.MaximumCheckLength);
}
