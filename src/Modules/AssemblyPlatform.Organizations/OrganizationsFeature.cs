using AssemblyPlatform.Data;
using AssemblyPlatform.Organizations.Contracts;
using CShells.AspNetCore.Features;
using CShells.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AssemblyPlatform.Organizations;

[ShellFeature("Organizations")]
public sealed class OrganizationsFeature : IWebShellFeature
{
    public void ConfigureServices(IServiceCollection services) =>
        services
            .AddModuleDatabase<OrganizationsDbContext>(OrganizationsDbContext.Schema)
            .AddScoped<AddOnce>()
            .AddScoped<IOrganizationDirectory, OrganizationDirectory>();

    public void MapEndpoints(IEndpointRouteBuilder endpoints, IHostEnvironment? environment)
    {
        OrganizationEndpoints.Map(endpoints);
        TeamEndpoints.Map(endpoints);
        ProjectEndpoints.Map(endpoints);
        RepositoryEndpoints.Map(endpoints);
        RoleEndpoints.Map(endpoints);
        AgentEndpoints.Map(endpoints);
    }
}
