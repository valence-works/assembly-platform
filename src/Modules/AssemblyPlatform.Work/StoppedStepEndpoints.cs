using AssemblyPlatform.Data;
using AssemblyPlatform.Data.Queue;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

/// <param name="Id">The step.</param>
/// <param name="OutcomeId">The outcome that cannot go on.</param>
/// <param name="Error">What went wrong the last time.</param>
internal sealed record StoppedStepResponse(long Id, Guid OutcomeId, string? Error);

/// <summary>Steps of Assembly itself that failed too often. The founder can start them again.</summary>
internal static class StoppedStepEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var steps = endpoints
            .MapGroup("api/organizations/{organizationId:guid}/stopped-steps")
            .WithTags("Work");
        steps.MapGet("", ListAsync).WithName("listStoppedSteps");
        steps.MapPut("{id:long}/restart", RestartAsync).WithName("restartStep");
    }

    private static async Task<Ok<List<StoppedStepResponse>>> ListAsync(
        Guid organizationId,
        [FromServices] WorkDbContext database,
        [FromServices] WorkQueue queue,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await FindAsync(organizationId, database, queue, cancellationToken));

    private static async Task<Results<NoContent, NotFound>> RestartAsync(
        Guid organizationId,
        long id,
        [FromServices] WorkDbContext database,
        [FromServices] WorkQueue queue,
        [FromServices] DatabaseTransaction transaction,
        CancellationToken cancellationToken)
    {
        var stopped = await FindAsync(organizationId, database, queue, cancellationToken);
        if (!stopped.Exists(step => step.Id == id))
        {
            return TypedResults.NotFound();
        }

        await transaction.RunAsync(() => queue.RestartAsync(id, cancellationToken), cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>A step is about an outcome, or about one of its sessions once agents run.</summary>
    private static async Task<List<StoppedStepResponse>> FindAsync(
        Guid organizationId,
        WorkDbContext database,
        WorkQueue queue,
        CancellationToken cancellationToken)
    {
        var steps = await queue.ListStoppedAsync(cancellationToken);
        var subjects = steps.ConvertAll(step => step.SubjectId);
        var outcomes = await database.Outcomes
            .Where(outcome => outcome.OrganizationId == organizationId)
            .Where(outcome => subjects.Contains(outcome.Id))
            .Select(outcome => new { SubjectId = outcome.Id, OutcomeId = outcome.Id })
            .Union(from session in database.Sessions
                   join outcome in database.Outcomes on session.OutcomeId equals outcome.Id
                   where outcome.OrganizationId == organizationId && subjects.Contains(session.Id)
                   select new { SubjectId = session.Id, session.OutcomeId })
            .ToDictionaryAsync(pair => pair.SubjectId, pair => pair.OutcomeId, cancellationToken);
        return
        [
            .. steps
                .Where(step => outcomes.ContainsKey(step.SubjectId))
                .Select(step => new StoppedStepResponse(step.Id, outcomes[step.SubjectId], step.LastError)),
        ];
    }
}
