using AssemblyPlatform.Work.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal sealed record SessionResponse(
    Guid Id,
    Guid AgentId,
    SessionPurpose Purpose,
    Guid? TaskId,
    SessionState State,
    string? Problem,
    decimal Spent,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt);

internal static class SessionEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints
            .MapGet("api/organizations/{organizationId:guid}/outcomes/{outcomeId:guid}/sessions", ListAsync)
            .WithTags("Work")
            .WithName("listSessions");

    private static async Task<Ok<List<SessionResponse>>> ListAsync(
        Guid organizationId,
        Guid outcomeId,
        [FromServices] WorkDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await database.Sessions
            .Where(session => session.OutcomeId == outcomeId)
            .Where(_ => database.Outcomes.Any(o => o.Id == outcomeId && o.OrganizationId == organizationId))
            .OrderBy(session => session.StartedAt)
            .Select(session => new SessionResponse(
                session.Id,
                session.AgentId,
                session.Purpose,
                session.TaskId,
                session.State,
                session.Problem,
                session.Spent,
                session.StartedAt,
                session.EndedAt))
            .ToListAsync(cancellationToken));
}
