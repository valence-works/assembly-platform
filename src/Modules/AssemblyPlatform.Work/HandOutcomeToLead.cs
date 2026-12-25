using AssemblyPlatform.Data.Queue;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

/// <summary>The first step after a founder states an outcome.</summary>
internal sealed class HandOutcomeToLead(WorkDbContext database) : IQueueHandler
{
    public const string StepKind = "work.hand-outcome-to-lead";

    public string Kind => StepKind;

    public async Task HandleAsync(Guid subjectId, CancellationToken cancellationToken)
    {
        var outcome = await database.Outcomes.SingleAsync(o => o.Id == subjectId, cancellationToken);
        outcome.HandToLead();
        await database.SaveChangesAsync(cancellationToken);
    }
}
