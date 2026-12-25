using AssemblyPlatform.Authority.Contracts;
using AssemblyPlatform.Data;
using CShells.AspNetCore.Features;
using CShells.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AssemblyPlatform.Authority;

[ShellFeature("Authority", DependsOn = ["Organizations"])]
public sealed class AuthorityFeature : IWebShellFeature
{
    public void ConfigureServices(IServiceCollection services) =>
        services
            .AddModuleDatabase<AuthorityDbContext>(AuthorityDbContext.Schema)
            .AddScoped<SetRolePermissions>()
            .AddScoped<IRolePermissions, RolePermissions>();

    public void MapEndpoints(IEndpointRouteBuilder endpoints, IHostEnvironment? environment) =>
        PermissionEndpoints.Map(endpoints);
}
