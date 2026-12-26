using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace AssemblyPlatform.Agents;

internal static class ProgramEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("api/agent-programs", List).WithTags("Agents").WithName("listAgentPrograms");

    /// <summary>What agents can run on, the default first. Without any, no agent starts.</summary>
    private static Ok<List<string>> List([FromServices] IOptions<AgentSettings> settings) =>
        TypedResults.Ok(settings.Value.Programs.ConvertAll(program => program.Name));
}
