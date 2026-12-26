using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal static class WorkQueries
{
    /// <summary>An organization that never chose gets the careful defaults.</summary>
    public static async Task<OutcomeRules> FindRulesAsync(
        this WorkDbContext database,
        Guid organizationId,
        CancellationToken cancellationToken) =>
        (await database.Settings
            .AsNoTracking()
            .SingleOrDefaultAsync(settings => settings.OrganizationId == organizationId, cancellationToken))?.Rules
        ?? new OutcomeRules();

    public static Task<bool> IsPausedAsync(
        this WorkDbContext database,
        Guid organizationId,
        CancellationToken cancellationToken) =>
        database.Settings.AnyAsync(
            settings => settings.OrganizationId == organizationId && settings.IsPaused, cancellationToken);

    /// <summary>Returns the tasks of these outcomes, for each outcome in the order of its plan.</summary>
    public static Task<List<TaskProgress>> ListProgressAsync(
        this WorkDbContext database,
        IReadOnlyList<Guid> outcomeIds,
        CancellationToken cancellationToken) =>
        database.Tasks
            .Where(task => outcomeIds.Contains(task.OutcomeId))
            .OrderBy(task => task.Position)
            .Select(task => new TaskProgress(
                task.OutcomeId,
                task.Id,
                task.Title,
                database.Assignments
                    .Where(assignment => assignment.TaskId == task.Id
                        && assignment.State != AssignmentState.Withdrawn)
                    .Select(assignment => (Guid?)assignment.AgentId)
                    .SingleOrDefault(),
                database.Submissions.Count(submission => submission.TaskId == task.Id),
                database.Submissions
                    .Where(submission => submission.TaskId == task.Id)
                    .OrderByDescending(submission => submission.Number)
                    .Select(submission => (SubmissionState?)submission.State)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);

    public static Task<int> CountUnassignedAsync(
        this WorkDbContext database,
        Guid outcomeId,
        CancellationToken cancellationToken) =>
        database.Tasks.CountAsync(
            task => task.OutcomeId == outcomeId && !database.Assignments.Any(assignment =>
                assignment.TaskId == task.Id && assignment.State != AssignmentState.Withdrawn),
            cancellationToken);
}
