using AssemblyPlatform.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Organizations;

internal sealed record AgentResponse(Guid Id, string Name, Guid RoleId);

internal sealed record AddAgentRequest(string Name, Guid RoleId);

internal static class AgentEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var agents = endpoints.MapGroup("api/organizations/{organizationId:guid}/agents").WithTags("Organizations");
        agents.MapGet("", ListAsync).WithName("listAgents");
        agents.MapPut("{id:guid}", AddAsync).WithName("addAgent");
    }

    private static async Task<Ok<List<AgentResponse>>> ListAsync(
        Guid organizationId,
        [FromServices] OrganizationsDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await database.Agents
            .Where(agent => agent.OrganizationId == organizationId)
            .OrderBy(agent => agent.Name)
            .Select(agent => new AgentResponse(agent.Id, agent.Name, agent.RoleId))
            .ToListAsync(cancellationToken));

    private static async Task<Results<Ok<AgentResponse>, NotFound, ValidationProblem, Conflict>> AddAsync(
        [AsParameters] MemberAddress address,
        AddAgentRequest request,
        [FromServices] OrganizationsDbContext database,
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
        var roleExists = await database.Roles.AnyAsync(
            role => role.Id == request.RoleId && role.OrganizationId == address.OrganizationId,
            cancellationToken);
        if (!roleExists)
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
            ? TypedResults.Ok(new AgentResponse(stored.Id, stored.Name, stored.RoleId))
            : TypedResults.Conflict();
    }
}
