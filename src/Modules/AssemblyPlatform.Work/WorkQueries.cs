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

    public static Task<int> CountUnassignedAsync(
        this WorkDbContext database,
        Guid outcomeId,
        CancellationToken cancellationToken) =>
        database.Tasks.CountAsync(
            task => task.OutcomeId == outcomeId && !database.Assignments.Any(assignment =>
                assignment.TaskId == task.Id && assignment.State != AssignmentState.Withdrawn),
            cancellationToken);
}
