using AssemblyPlatform.Data;
using AssemblyPlatform.Work.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal sealed class Plans(WorkDbContext database)
{
    private const int MaximumTasks = 20;

    /// <summary>
    /// Adds tasks to an outcome. After the founder asked for changes they come on top of the finished ones.
    /// Returns why it refuses, or null when it is done.
    /// </summary>
    public async Task<string?> AddAsync(
        Outcome outcome,
        IReadOnlyList<PlannedTask> tasks,
        CancellationToken cancellationToken)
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

        var last = await database.Tasks
            .Where(task => task.OutcomeId == outcome.Id)
            .MaxAsync(task => (int?)task.Position, cancellationToken) ?? 0;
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

    private static bool IsComplete(PlannedTask task) =>
        TextColumn.Accepts(task.Title.Trim(), OutcomeTask.MaximumTitleLength)
        && TextColumn.Accepts(task.Check.Trim(), OutcomeTask.MaximumCheckLength);
}
