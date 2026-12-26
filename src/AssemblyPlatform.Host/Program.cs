using System.Text.Json.Serialization;
using AssemblyPlatform.Agents;
using AssemblyPlatform.Authority;
using AssemblyPlatform.Data;
using AssemblyPlatform.Host;
using AssemblyPlatform.Organizations;
using AssemblyPlatform.Repositories;
using AssemblyPlatform.Work;
using CShells.AspNetCore.Extensions;
using CShells.DependencyInjection;
using Npgsql;

var command = HostCommands.Find(args);
var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(json =>
{
    json.SerializerOptions.RespectNullableAnnotations = true;
    json.SerializerOptions.RespectRequiredConstructorParameters = true;
    json.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
    json.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
});
builder.Services.AddOpenApi();
builder.Services.AddAssemblyData(
    builder.Configuration.GetConnectionString("Assembly")
    ?? throw new InvalidOperationException("Set the connection string 'Assembly'."));
builder.Services.AddSingleton<PlatformShell>();

builder.AddShells(shells =>
{
    shells.ShareSingletonWithShells<NpgsqlDataSource>();
    shells.WithAssemblies(
        typeof(OrganizationsFeature).Assembly,
        typeof(AuthorityFeature).Assembly,
        typeof(WorkFeature).Assembly,
        typeof(RepositoriesFeature).Assembly,
        typeof(AgentsFeature).Assembly);
    shells.AddShell(PlatformShell.Name, shell => shell
        .WithFeatures("Organizations", "Authority", "Work", "Repositories", "Agents")
        .WithConfiguration("WebRouting:Path", ""));
});
if (command is null)
{
    // After AddShells, because services stop in reverse order and the shells wait for a running step.
    builder.Services.AddHostedService<Dispatcher>();
    builder.Services.AddHostedService<PeriodicChecks>();
}

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapOpenApi();
app.MapShells();

await (command?.Invoke(app) ?? app.RunAsync());
