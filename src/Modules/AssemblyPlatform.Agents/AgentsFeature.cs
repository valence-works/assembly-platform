using AssemblyPlatform.Data;
using CShells.AspNetCore.Features;
using CShells.Features;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AssemblyPlatform.Agents;

[ShellFeature("Agents", DependsOn = ["Organizations", "Work", "Repositories"])]
public sealed class AgentsFeature : IWebShellFeature
{
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddOptions<AgentSettings>().BindConfiguration(AgentSettings.Section);
        services
            .AddHttpContextAccessor()
            .AddSingleton<Workspaces>()
            .AddSingleton<AgentRuns>()
            .AddScoped<Preparation>()
            .AddScoped<AgentRun>()
            .AddScoped<IPeriodicCheck, StartAgents>()
            .AddMcpServer()
            .WithHttpTransport(options => options.Stateless = true)
            .WithTools<AssemblyTools>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints, IHostEnvironment? environment)
    {
        ProgramEndpoints.Map(endpoints);

        // Agents do not sign in like the founder. Each brings the key of its session.
        endpoints.MapMcp(AssemblyTools.Path).AllowAnonymous();
    }
}
