using AssemblyPlatform.Organizations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal sealed record HistoryResponse(
    long Id,
    Guid? OutcomeId,
    Guid? TaskId,
    HistoryKind Kind,
    Guid? AgentId,
    string? Text,
    ActionKind? Refused,
    DateTimeOffset HappenedAt);

internal static class HistoryEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints
            .MapGet("api/organizations/{organizationId:guid}/outcomes/{outcomeId:guid}/history", ListAsync)
            .WithTags("Work")
            .WithName("listHistory");
        endpoints
            .MapGet("api/organizations/{organizationId:guid}/projects/{projectId:guid}/conversation", ListConversationAsync)
            .WithTags("Work")
            .WithName("listConversation");
    }

    private static async Task<Ok<List<HistoryResponse>>> ListAsync(
        Guid organizationId,
        Guid outcomeId,
        [FromServices] WorkDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await ToResponses(
            database.History
                .Where(entry => entry.OutcomeId == outcomeId)
                .Where(_ => database.Outcomes.Any(o => o.Id == outcomeId && o.OrganizationId == organizationId)))
            .ToListAsync(cancellationToken));

    /// <summary>What concerns the founder, without what agents do among themselves.</summary>
    private static async Task<Results<Ok<List<HistoryResponse>>, NotFound>> ListConversationAsync(
        Guid organizationId,
        Guid projectId,
        [FromServices] WorkDbContext database,
        [FromServices] IOrganizationDirectory organizations,
        CancellationToken cancellationToken) =>
        await organizations.HasProjectAsync(organizationId, projectId, cancellationToken)
            ? TypedResults.Ok(await ToResponses(
                database.History
                    .Where(entry => entry.ProjectId == projectId)
                    .Where(entry => entry.Kind != HistoryKind.ActionRefused
                        && (entry.TaskId == null || entry.AgentId == null)))
                .ToListAsync(cancellationToken))
            : TypedResults.NotFound();

    private static IQueryable<HistoryResponse> ToResponses(IQueryable<HistoryEntry> entries) =>
        entries
            .OrderBy(entry => entry.Id)
            .Select(entry => new HistoryResponse(
                entry.Id,
                entry.OutcomeId,
                entry.TaskId,
                entry.Kind,
                entry.AgentId,
                entry.Text,
                entry.Refused,
                entry.HappenedAt));
}
