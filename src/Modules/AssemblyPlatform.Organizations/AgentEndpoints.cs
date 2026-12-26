using AssemblyPlatform.Data;
using AssemblyPlatform.Organizations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Organizations;

internal sealed record AgentResponse(Guid Id, string Name, Guid RoleId, string? Program);

internal sealed record AddAgentRequest(string Name, Guid RoleId);

/// <param name="Program">What the agent runs on, or null for the default.</param>
internal sealed record PickProgramRequest(string? Program);

internal static class AgentEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var agents = endpoints.MapGroup("api/organizations/{organizationId:guid}/agents").WithTags("Organizations");
        agents.MapGet("", ListAsync).WithName("listAgents");
        agents.MapPut("{id:guid}", AddAsync).WithName("addAgent");
        agents.MapPut("{id:guid}/program", PickProgramAsync).WithName("pickProgram");
    }

    private static async Task<Ok<List<AgentResponse>>> ListAsync(
        Guid organizationId,
        [FromServices] OrganizationsDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await database.Agents
            .Where(agent => agent.OrganizationId == organizationId)
            .OrderBy(agent => agent.Name)
            .Select(agent => new AgentResponse(agent.Id, agent.Name, agent.RoleId, agent.Program))
            .ToListAsync(cancellationToken));

    private static async Task<Results<Ok<AgentResponse>, NotFound, ValidationProblem, Conflict>> AddAsync(
        [AsParameters] MemberAddress address,
        AddAgentRequest request,
        [FromServices] IOrganizationDirectory organizations,
        [FromServices] AddOnce addOnce,
        CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (!TextColumn.Accepts(name, Agent.MaximumNameLength))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["name"] = [$"Enter an agent name of 1 to {Agent.MaximumNameLength} characters."],
            });
        }

        // A role of another organization is reported as missing, so its existence does not leak.
        if (!await organizations.HasRoleAsync(address.OrganizationId, request.RoleId, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        var stored = await addOnce.RunAsync(
            address.Id,
            new Agent
            {
                Id = address.Id,
                OrganizationId = address.OrganizationId,
                RoleId = request.RoleId,
                Name = name,
            },
            cancellationToken);

        return stored.OrganizationId == address.OrganizationId
            && stored.RoleId == request.RoleId
            && stored.Name == name
            ? TypedResults.Ok(new AgentResponse(stored.Id, stored.Name, stored.RoleId, stored.Program))
            : TypedResults.Conflict();
    }

    /// <summary>
    /// Counts from the next session on. A name that is not set up is no mistake here, because the
    /// configuration may still change: the agent says so when it has to start.
    /// </summary>
    private static async Task<Results<NoContent, NotFound, ValidationProblem>> PickProgramAsync(
        [AsParameters] MemberAddress address,
        PickProgramRequest request,
        [FromServices] OrganizationsDbContext database,
        CancellationToken cancellationToken)
    {
        var program = request.Program?.Trim();
        if (program is not null && !TextColumn.Accepts(program, Agent.MaximumNameLength))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["program"] = [$"Enter a program name of 1 to {Agent.MaximumNameLength} characters."],
            });
        }

        var changed = await database.Agents
            .Where(agent => agent.Id == address.Id && agent.OrganizationId == address.OrganizationId)
            .ExecuteUpdateAsync(agent => agent.SetProperty(a => a.Program, program), cancellationToken);
        return changed == 1 ? TypedResults.NoContent() : TypedResults.NotFound();
    }
}
