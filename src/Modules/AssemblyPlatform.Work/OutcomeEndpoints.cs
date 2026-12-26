using AssemblyPlatform.Data;
using AssemblyPlatform.Organizations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace AssemblyPlatform.Work;

internal sealed record StateOutcomeRequest(Guid ProjectId, string Statement);

internal static class OutcomeEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var outcomes = endpoints.MapGroup("api/organizations/{organizationId:guid}/outcomes").WithTags("Work");
        outcomes.MapGet("", ListAsync).WithName("listOutcomes");
        outcomes.MapPut("{id:guid}", StateAsync).WithName("stateOutcome");
    }

    private static async Task<Ok<List<OutcomeResponse>>> ListAsync(
        Guid organizationId,
        [FromServices] OutcomeOverview overview,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await overview.ListAsync(organizationId, cancellationToken));

    /// <summary>The caller picks the id, so sending the same request twice states one outcome.</summary>
    private static async Task<Results<Accepted, NotFound, ValidationProblem, Conflict>> StateAsync(
        [AsParameters] OutcomeAddress address,
        StateOutcomeRequest request,
        [FromServices] WorkDbContext database,
        [FromServices] IOrganizationDirectory organizations,
        [FromServices] StateOutcome stateOutcome,
        CancellationToken cancellationToken)
    {
        var statement = request.Statement.Trim();
        if (!TextColumn.Accepts(statement, Outcome.MaximumStatementLength))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["statement"] = [$"Describe the outcome in 1 to {Outcome.MaximumStatementLength} characters."],
            });
        }

        if (!await organizations.HasProjectAsync(address.OrganizationId, request.ProjectId, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        var rules = await database.FindRulesAsync(address.OrganizationId, cancellationToken);
        var stored = await stateOutcome.RunAsync(
            new Outcome
            {
                Id = address.Id,
                OrganizationId = address.OrganizationId,
                ProjectId = request.ProjectId,
                Statement = statement,
                Rules = rules,
                PlanningCap = rules.SpendingCap,
            },
            cancellationToken);

        return stored.OrganizationId == address.OrganizationId
            && stored.ProjectId == request.ProjectId
            && stored.Statement == statement
            ? TypedResults.Accepted((string?)null)
            : TypedResults.Conflict();
    }
}

internal sealed record OutcomeAddress(Guid OrganizationId, Guid Id);
