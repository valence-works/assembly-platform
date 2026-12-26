using AssemblyPlatform.Data;
using AssemblyPlatform.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

/// <summary>Checks where a plan does its work, and which other outcome it has to wait for.</summary>
internal sealed class PlanPlacement(
    WorkDbContext database,
    DatabaseTransaction transaction,
    IOrganizationDirectory organizations)
{
    /// <summary>
    /// An outcome changes one repository. A change across two is two outcomes, one after the other.
    /// Returns null when the plan does not make clear which one.
    /// </summary>
    public async Task<Guid?> FindRepositoryAsync(
        Outcome outcome,
        Guid? named,
        CancellationToken cancellationToken)
    {
        var repositories = await organizations.ListRepositoriesAsync(outcome.ProjectId, cancellationToken);
        var isClear = named is null ? repositories.Count == 1 : repositories.Exists(r => r.Id == named);
        return isClear ? named ?? repositories[0].Id : null;
    }

    /// <summary>Returns why this outcome cannot wait like this, or null when it can.</summary>
    public async Task<string?> RefuseWaitAsync(Outcome outcome, Wait wait, CancellationToken cancellationToken)
    {
        if (!TextColumn.Accepts(wait.Reason, Wait.MaximumReasonLength))
        {
            return $"Say why this outcome has to wait in 1 to {Wait.MaximumReasonLength} characters.";
        }

        // Plans of one project are made one at a time, so no other plan can close the circle meanwhile.
        await transaction.LockAsync(outcome.ProjectId, cancellationToken);
        Guid? next = wait.OutcomeId;
        while (next is { } id)
        {
            if (id == outcome.Id)
            {
                return "These outcomes would wait for each other.";
            }

            var other = await database.Outcomes
                .AsNoTracking()
                .SingleOrDefaultAsync(o => o.Id == id && o.ProjectId == outcome.ProjectId, cancellationToken);
            if (other is null)
            {
                return "There is no such outcome to wait for.";
            }

            next = other.Wait?.OutcomeId;
        }

        return null;
    }
}
