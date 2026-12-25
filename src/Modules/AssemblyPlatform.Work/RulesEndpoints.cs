using AssemblyPlatform.Data;
using AssemblyPlatform.Organizations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal sealed record RulesResponse(OutcomeRules Rules);

internal sealed record SetRulesRequest(OutcomeRules Rules);

internal static class RulesEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var rules = endpoints.MapGroup("api/organizations/{organizationId:guid}/rules").WithTags("Work");
        rules.MapGet("", GetAsync).WithName("getRules");
        rules.MapPut("", SetAsync).WithName("setRules");
    }

    private static async Task<Ok<RulesResponse>> GetAsync(
        Guid organizationId,
        [FromServices] WorkDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(new RulesResponse(await database.FindRulesAsync(organizationId, cancellationToken)));

    private static async Task<Results<NoContent, NotFound>> SetAsync(
        Guid organizationId,
        SetRulesRequest request,
        [FromServices] WorkDbContext database,
        [FromServices] DatabaseTransaction transaction,
        [FromServices] IOrganizationDirectory organizations,
        CancellationToken cancellationToken)
    {
        if (!await organizations.ExistsAsync(organizationId, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        await transaction.RunExclusiveAsync(
            organizationId,
            async () =>
            {
                var stored = await database.Rules.FindAsync([organizationId], cancellationToken);
                if (stored is null)
                {
                    database.Add(new OrganizationRules { OrganizationId = organizationId, Rules = request.Rules });
                }
                else
                {
                    stored.Rules = request.Rules;
                }

                return await database.SaveChangesAsync(cancellationToken);
            },
            cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>An organization that never chose gets the careful defaults.</summary>
    public static async Task<OutcomeRules> FindRulesAsync(
        this WorkDbContext database,
        Guid organizationId,
        CancellationToken cancellationToken) =>
        (await database.Rules
            .AsNoTracking()
            .SingleOrDefaultAsync(rules => rules.OrganizationId == organizationId, cancellationToken))?.Rules
        ?? new OutcomeRules();
}
