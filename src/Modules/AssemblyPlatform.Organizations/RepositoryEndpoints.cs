using AssemblyPlatform.Organizations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Organizations;

internal sealed record RepositoryResponse(Guid Id, Guid ProjectId, string Url);

internal sealed record AddRepositoryRequest(Guid ProjectId, string Url);

internal sealed record MoveRepositoryRequest(string Url);

internal static class RepositoryEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var repositories = endpoints
            .MapGroup("api/organizations/{organizationId:guid}/repositories")
            .WithTags("Organizations");
        repositories.MapGet("", ListAsync).WithName("listRepositories");
        repositories.MapPut("{id:guid}", AddAsync).WithName("addRepository");
        repositories.MapPut("{id:guid}/url", MoveAsync).WithName("moveRepository");
    }

    private static async Task<Ok<List<RepositoryResponse>>> ListAsync(
        Guid organizationId,
        [FromServices] OrganizationsDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await database.Repositories
            .Where(repository => repository.OrganizationId == organizationId)
            .OrderBy(repository => repository.Url)
            .Select(repository => new RepositoryResponse(repository.Id, repository.ProjectId, repository.Url))
            .ToListAsync(cancellationToken));

    private static async Task<Results<Ok<RepositoryResponse>, NotFound, ValidationProblem, Conflict>> AddAsync(
        [AsParameters] MemberAddress address,
        AddRepositoryRequest request,
        [FromServices] IOrganizationDirectory organizations,
        [FromServices] AddOnce addOnce,
        CancellationToken cancellationToken)
    {
        var url = request.Url.Trim();
        var errors = Validate(url);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        if (!await organizations.HasProjectAsync(address.OrganizationId, request.ProjectId, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        var stored = await addOnce.RunAsync(
            address.Id,
            new Repository
            {
                Id = address.Id,
                OrganizationId = address.OrganizationId,
                ProjectId = request.ProjectId,
                Url = url,
            },
            cancellationToken);

        return stored.OrganizationId == address.OrganizationId
            && stored.ProjectId == request.ProjectId
            && stored.Url == url
            ? TypedResults.Ok(new RepositoryResponse(stored.Id, stored.ProjectId, stored.Url))
            : TypedResults.Conflict();
    }

    /// <summary>For a repository that moved, or whose address was wrong. Its outcomes go on at the new one.</summary>
    private static async Task<Results<NoContent, NotFound, ValidationProblem>> MoveAsync(
        [AsParameters] MemberAddress address,
        MoveRepositoryRequest request,
        [FromServices] OrganizationsDbContext database,
        CancellationToken cancellationToken)
    {
        var url = request.Url.Trim();
        var errors = Validate(url);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var changed = await database.Repositories
            .Where(repository => repository.Id == address.Id && repository.OrganizationId == address.OrganizationId)
            .ExecuteUpdateAsync(repository => repository.SetProperty(r => r.Url, url), cancellationToken);
        return changed == 1 ? TypedResults.NoContent() : TypedResults.NotFound();
    }

    private static Dictionary<string, string[]> Validate(string url) =>
        Repository.IsAllowed(url)
            ? []
            : new() { ["url"] = ["Enter an address that starts with https://, without a user name or password."] };
}
