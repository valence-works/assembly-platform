using System.Text.Json.Serialization;
using AssemblyPlatform.Authority;
using AssemblyPlatform.Data;
using AssemblyPlatform.Host;
using AssemblyPlatform.Organizations;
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
if (command is null)
{
    builder.Services.AddHostedService<Dispatcher>();
}

builder.AddShells(shells =>
{
    shells.ShareSingletonWithShells<NpgsqlDataSource>();
    shells.WithAssemblies(
        typeof(OrganizationsFeature).Assembly,
        typeof(AuthorityFeature).Assembly,
        typeof(WorkFeature).Assembly);
    shells.AddShell(PlatformShell.Name, shell => shell
        .WithFeatures("Organizations", "Authority", "Work")
        .WithConfiguration("WebRouting:Path", ""));
});

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapOpenApi();
app.MapShells();

await (command?.Invoke(app) ?? app.RunAsync());
