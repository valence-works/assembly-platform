using AssemblyPlatform.Authority.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal sealed record TaskResponse(Guid Id, string Title, string Check);

internal sealed record AgentRequestResponse(
    Guid Id,
    Guid AgentId,
    Permission Action,
    string? Refusal,
    DateTimeOffset AnsweredAt);

/// <summary>What the team has done with an outcome so far.</summary>
internal static class ProgressEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var outcome = endpoints
            .MapGroup("api/organizations/{organizationId:guid}/outcomes/{outcomeId:guid}")
            .WithTags("Work");
        outcome.MapGet("tasks", ListTasksAsync).WithName("listTasks");
        outcome.MapGet("agent-requests", ListRequestsAsync).WithName("listAgentRequests");
    }

    private static async Task<Ok<List<TaskResponse>>> ListTasksAsync(
        Guid organizationId,
        Guid outcomeId,
        [FromServices] WorkDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await database.Tasks
            .Where(task => task.OutcomeId == outcomeId)
            .Where(_ => database.Outcomes.Any(o => o.Id == outcomeId && o.OrganizationId == organizationId))
            .OrderBy(task => task.Position)
            .Select(task => new TaskResponse(task.Id, task.Title, task.Check))
            .ToListAsync(cancellationToken));

    private static async Task<Ok<List<AgentRequestResponse>>> ListRequestsAsync(
        Guid organizationId,
        Guid outcomeId,
        [FromServices] WorkDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await database.Requests
            .Where(request => request.OrganizationId == organizationId && request.OutcomeId == outcomeId)
            .OrderBy(request => request.AnsweredAt)
            .Select(request => new AgentRequestResponse(
                request.Id, request.AgentId, request.Action, request.Refusal, request.AnsweredAt))
            .ToListAsync(cancellationToken));
}
