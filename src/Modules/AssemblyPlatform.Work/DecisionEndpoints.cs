using AssemblyPlatform.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal sealed record DecideRequest(
    DecisionKind Kind,
    string? Words,
    int? PlanNumber,
    string? Commit,
    Guid? TaskId,
    decimal? Cap);

internal sealed record DecisionResponse(
    Guid Id,
    DecisionKind Kind,
    string? Words,
    string? Commit,
    DateTimeOffset DecidedAt);

internal sealed record RefusalResponse(string Refusal);

internal sealed record DecisionAddress(Guid OrganizationId, Guid OutcomeId, Guid Id);

/// <summary>What the founder decides about a plan, a result, or work that is under way.</summary>
internal static class DecisionEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var decisions = endpoints
            .MapGroup("api/organizations/{organizationId:guid}/outcomes/{outcomeId:guid}/decisions")
            .WithTags("Work");
        decisions.MapGet("", ListAsync).WithName("listDecisions");
        decisions.MapPut("{id:guid}", DecideAsync).WithName("decide");
    }

    private static async Task<Ok<List<DecisionResponse>>> ListAsync(
        Guid organizationId,
        Guid outcomeId,
        [FromServices] WorkDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await database.Decisions
            .Where(decision => decision.OutcomeId == outcomeId)
            .Where(_ => database.Outcomes.Any(o => o.Id == outcomeId && o.OrganizationId == organizationId))
            .OrderBy(decision => decision.DecidedAt)
            .Select(decision => new DecisionResponse(
                decision.Id, decision.Kind, decision.Words, decision.Commit, decision.DecidedAt))
            .ToListAsync(cancellationToken));

    private static async Task<Results<NoContent, NotFound, ValidationProblem, Conflict<RefusalResponse>>> DecideAsync(
        [AsParameters] DecisionAddress address,
        DecideRequest request,
        [FromServices] WorkDbContext database,
        [FromServices] DecideOutcome decideOutcome,
        CancellationToken cancellationToken)
    {
        var words = string.IsNullOrWhiteSpace(request.Words) ? null : request.Words.Trim();
        var needsWords = request.Kind is DecisionKind.ChangePlan or DecisionKind.AskForChanges;
        if (words is null ? needsWords : !TextColumn.Accepts(words, Decision.MaximumWordsLength))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["words"] = [$"Say what should change in 1 to {Decision.MaximumWordsLength} characters."],
            });
        }

        if (!await database.Outcomes.AnyAsync(
                outcome => outcome.Id == address.OutcomeId && outcome.OrganizationId == address.OrganizationId,
                cancellationToken))
        {
            return TypedResults.NotFound();
        }

        var refusal = await decideOutcome.RunAsync(
            new Decision
            {
                Id = address.Id,
                OutcomeId = address.OutcomeId,
                Kind = request.Kind,
                Words = words,
                PlanNumber = request.Kind is DecisionKind.ApprovePlan or DecisionKind.ChangePlan
                    ? request.PlanNumber
                    : null,
                Commit = request.Kind is DecisionKind.Accept or DecisionKind.AskForChanges ? request.Commit : null,
                TaskId = request.Kind is DecisionKind.RaiseCap or DecisionKind.ReplaceAgent ? request.TaskId : null,
                Cap = request.Kind == DecisionKind.RaiseCap ? request.Cap : null,
            },
            cancellationToken);
        return refusal is null
            ? TypedResults.NoContent()
            : TypedResults.Conflict(new RefusalResponse(refusal));
    }
}
