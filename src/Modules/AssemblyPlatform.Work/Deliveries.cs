using AssemblyPlatform.Data;
using AssemblyPlatform.Data.Queue;
using AssemblyPlatform.Work.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal sealed class Deliveries(
    WorkDbContext database,
    DatabaseTransaction transaction,
    WorkQueue queue,
    History history) : IDeliveries
{
    public const int MaximumProblemLength = 1000;

    private IQueryable<Outcome> Undelivered =>
        database.Outcomes
            .AsNoTracking()
            .Where(outcome => outcome.MergedAt == null && outcome.ResultCommit != null && outcome.RepositoryId != null)
            .Where(outcome => outcome.State == OutcomeState.Ready
                || outcome.State == OutcomeState.Accepted
                || (outcome.State == OutcomeState.Rejected && outcome.Delivery!.State == DeliveryState.Open))
            .Where(outcome => !database.Settings.Any(settings =>
                settings.OrganizationId == outcome.OrganizationId && settings.IsPaused))
            .OrderBy(outcome => outcome.StatedAt);

    public async Task<List<ReviewedResult>> ListAsync(CancellationToken cancellationToken) =>
        (await Undelivered.ToListAsync(cancellationToken)).ConvertAll(Describe);

    public async Task<ReviewedResult?> FindAsync(Guid outcomeId, CancellationToken cancellationToken) =>
        await Undelivered.SingleOrDefaultAsync(outcome => outcome.Id == outcomeId, cancellationToken) is { } outcome
            ? Describe(outcome)
            : null;

    public Task RecordAsync(Guid outcomeId, Delivery delivery, CancellationToken cancellationToken) =>
        transaction.RunExclusiveAsync(
            outcomeId,
            async () =>
            {
                var outcome = await database.Outcomes.SingleAsync(o => o.Id == outcomeId, cancellationToken);
                var earlier = outcome.Delivery;
                var wasMerged = outcome.MergedAt is not null;
                outcome.Deliver(delivery with { Problem = Shorten(delivery.Problem) });
                if (delivery.PullRequestUrl is { } opened && opened != earlier?.PullRequestUrl)
                {
                    history.AddWithoutAgent(outcome, HistoryKind.PullRequestOpened, opened);
                }

                if (!wasMerged && outcome.MergedAt is not null)
                {
                    history.AddWithoutAgent(outcome, HistoryKind.ResultMerged, delivery.PullRequestUrl);
                    await queue.EnqueueAsync(AdvanceOutcome.StepKind, outcome.Id, cancellationToken);
                }

                return await database.SaveChangesAsync(cancellationToken);
            },
            cancellationToken);

    private static ReviewedResult Describe(Outcome outcome) =>
        new(
            outcome.Id,
            outcome.ProjectId,
            outcome.RepositoryId!.Value,
            outcome.Statement,
            outcome.ResultCommit!,
            FindGoal(outcome),
            outcome.Delivery);

    private static DeliveryGoal FindGoal(Outcome outcome)
    {
        if (outcome.State == OutcomeState.Rejected)
        {
            return DeliveryGoal.Withdraw;
        }

        return outcome.Rules.Merging switch
        {
            Merging.AfterReview => DeliveryGoal.Merge,
            Merging.OnAcceptance when outcome.State == OutcomeState.Accepted => DeliveryGoal.Merge,
            _ => DeliveryGoal.Offer,
        };
    }

    private static string? Shorten(string? problem) =>
        problem?.Length > MaximumProblemLength ? problem[..MaximumProblemLength] : problem;
}
