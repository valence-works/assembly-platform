using AssemblyPlatform.Data;
using AssemblyPlatform.Repositories.Contracts;
using CShells.AspNetCore.Features;
using CShells.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AssemblyPlatform.Repositories;

[ShellFeature("Repositories", DependsOn = ["Organizations", "Work"])]
public sealed class RepositoriesFeature : IWebShellFeature
{
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddOptions<RepositorySettings>().BindConfiguration(RepositorySettings.Section);
        services.AddOptions<GitHubSettings>().BindConfiguration(GitHubSettings.Section);
        services
            .AddSingleton<SourceCode>()
            .AddSingleton<ISourceCode>(provider => provider.GetRequiredService<SourceCode>())
            .AddSingleton<GitHub>()
            .AddSingleton<DeliveryRounds>()
            .AddScoped<DeliverResult>()
            .AddScoped<IPeriodicCheck, StartDeliveries>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints, IHostEnvironment? environment)
    {
        // Nobody asks this module anything over HTTP. How far a delivery is, shows on its outcome.
    }
}
