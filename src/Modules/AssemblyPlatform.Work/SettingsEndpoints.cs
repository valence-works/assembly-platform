using AssemblyPlatform.Organizations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace AssemblyPlatform.Work;

internal sealed record SettingsResponse(OutcomeRules Rules, bool IsPaused);

internal sealed record SetRulesRequest(OutcomeRules Rules);

internal sealed record PauseRequest(bool IsPaused);

internal static class SettingsEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var organization = endpoints.MapGroup("api/organizations/{organizationId:guid}").WithTags("Work");
        organization.MapGet("settings", GetAsync).WithName("getSettings");
        organization.MapPut("rules", SetRulesAsync).WithName("setRules");
        organization.MapPut("pause", PauseAsync).WithName("pause");
    }

    private static async Task<Ok<SettingsResponse>> GetAsync(
        Guid organizationId,
        [FromServices] WorkDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(new SettingsResponse(
            await database.FindRulesAsync(organizationId, cancellationToken),
            await database.IsPausedAsync(organizationId, cancellationToken)));

    private static async Task<Results<NoContent, NotFound, ValidationProblem>> SetRulesAsync(
        Guid organizationId,
        SetRulesRequest request,
        [FromServices] ChangeSettings settings,
        [FromServices] IOrganizationDirectory organizations,
        CancellationToken cancellationToken)
    {
        if (request.Rules.FindProblem() is { } problem)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["rules"] = [problem] });
        }

        if (!await organizations.ExistsAsync(organizationId, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        await settings.SetRulesAsync(organizationId, request.Rules, cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>Stops every agent of the organization, or lets them go on.</summary>
    private static async Task<Results<NoContent, NotFound>> PauseAsync(
        Guid organizationId,
        PauseRequest request,
        [FromServices] ChangeSettings settings,
        [FromServices] IOrganizationDirectory organizations,
        CancellationToken cancellationToken)
    {
        if (!await organizations.ExistsAsync(organizationId, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        await settings.SetPausedAsync(organizationId, request.IsPaused, cancellationToken);
        return TypedResults.NoContent();
    }
}
