using System.Text.Json.Serialization;
using AssemblyPlatform.Agents;
using AssemblyPlatform.Authority;
using AssemblyPlatform.Data;
using AssemblyPlatform.Host;
using AssemblyPlatform.Organizations;
using AssemblyPlatform.Repositories;
using AssemblyPlatform.SignIn;
using AssemblyPlatform.Work;
using CShells.AspNetCore.Configuration;
using CShells.AspNetCore.Extensions;
using CShells.DependencyInjection;
using Npgsql;

var command = HostCommands.Find(args);
var builder = WebApplication.CreateBuilder(args);
var madeUpKey = SignInKey.MakeUpUnlessConfigured(builder.Configuration);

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
    ?? throw new InvalidOperationException("Set the connection string 'Assembly'. The README tells how."));
builder.Services.AddSingleton<PlatformShell>();

builder.AddShells(shells =>
{
    shells.ShareSingletonWithShells<NpgsqlDataSource>();
    shells.WithAuthenticationAndAuthorization();
    shells.WithAssemblies(
        typeof(SignInFeature).Assembly,
        typeof(OrganizationsFeature).Assembly,
        typeof(AuthorityFeature).Assembly,
        typeof(WorkFeature).Assembly,
        typeof(RepositoriesFeature).Assembly,
        typeof(AgentsFeature).Assembly);
    shells.AddShell(PlatformShell.Name, shell => shell
        .WithFeatures("SignIn", "Organizations", "Authority", "Work", "Repositories", "Agents")
        .WithConfiguration("WebRouting:Path", ""));
});

// After AddShells, which has to be first to put its own way of finding the sign-in of a module in place.
builder.Services.AddAuthentication();
builder.Services.AddAuthorization();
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
app.UseAuthentication();
app.UseAuthorization();
if (command is null && madeUpKey is not null)
{
    SignInKey.Announce(app, madeUpKey);
}

await (command?.Invoke(app) ?? app.RunAsync());
