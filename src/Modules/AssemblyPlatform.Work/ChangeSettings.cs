using AssemblyPlatform.Data;
using AssemblyPlatform.Data.Queue;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal sealed class ChangeSettings(WorkDbContext database, DatabaseTransaction transaction, WorkQueue queue)
{
    public Task SetRulesAsync(Guid organizationId, OutcomeRules rules, CancellationToken cancellationToken) =>
        RunAsync(organizationId, settings => settings.Rules = rules, cancellationToken);

    /// <summary>Queues a step for every open outcome, which stops its agents or puts them to work again.</summary>
    public Task SetPausedAsync(Guid organizationId, bool isPaused, CancellationToken cancellationToken) =>
        transaction.RunAsync(
            async () =>
            {
                await RunAsync(organizationId, settings => settings.IsPaused = isPaused, cancellationToken);
                var open = await database.Outcomes
                    .Where(outcome => outcome.OrganizationId == organizationId)
                    .Where(outcome => outcome.State != OutcomeState.Accepted && outcome.State != OutcomeState.Rejected)
                    .OrderBy(outcome => outcome.Id)
                    .Select(outcome => outcome.Id)
                    .ToListAsync(cancellationToken);
                foreach (var outcomeId in open)
                {
                    await queue.EnqueueAsync(AdvanceOutcome.StepKind, outcomeId, cancellationToken);
                }

                return true;
            },
            cancellationToken);

    private Task<int> RunAsync(
        Guid organizationId,
        Action<OrganizationSettings> change,
        CancellationToken cancellationToken) =>
        transaction.RunExclusiveAsync(
            organizationId,
            async () =>
            {
                var settings = await database.Settings.FindAsync([organizationId], cancellationToken);
                if (settings is null)
                {
                    settings = new OrganizationSettings { OrganizationId = organizationId };
                    database.Add(settings);
                }

                change(settings);
                return await database.SaveChangesAsync(cancellationToken);
            },
            cancellationToken);
}
