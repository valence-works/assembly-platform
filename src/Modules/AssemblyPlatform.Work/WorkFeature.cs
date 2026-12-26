using AssemblyPlatform.Data;
using AssemblyPlatform.Data.Queue;
using AssemblyPlatform.Work.Contracts;
using CShells.AspNetCore.Features;
using CShells.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AssemblyPlatform.Work;

[ShellFeature("Work", DependsOn = ["Organizations", "Authority"])]
public sealed class WorkFeature : IWebShellFeature
{
    public void ConfigureServices(IServiceCollection services) =>
        services
            .AddModuleDatabase<WorkDbContext>(WorkDbContext.Schema)
            .AddScoped<StateOutcome>()
            .AddScoped<WriteNote>()
            .AddScoped<DecideOutcome>()
            .AddScoped<AgentAccess>()
            .AddScoped<AgentRequests>()
            .AddScoped<History>()
            .AddScoped<Plans>()
            .AddScoped<PlanPlacement>()
            .AddScoped<Questions>()
            .AddScoped<Assignments>()
            .AddScoped<Submissions>()
            .AddScoped<TeamActions>()
            .AddScoped<ISessionActions, SessionActions>()
            .AddScoped<IAgentSessions, AgentSessions>()
            .AddScoped<ISessionBriefings, SessionBriefings>()
            .AddScoped<IDeliveries, Deliveries>()
            .AddScoped<NextSteps>()
            .AddScoped<OutcomeOverview>()
            .AddScoped<StuckWork>()
            .AddScoped<Interventions>()
            .AddScoped<ChangeSettings>()
            .AddScoped<IPeriodicCheck, CheckOnWork>()
            .AddScoped<IQueueHandler, AdvanceOutcome>()
            .AddScoped<IQueueHandler, WakeWaiting>();

    public void MapEndpoints(IEndpointRouteBuilder endpoints, IHostEnvironment? environment)
    {
        OutcomeEndpoints.Map(endpoints);
        NoteEndpoints.Map(endpoints);
        DecisionEndpoints.Map(endpoints);
        SettingsEndpoints.Map(endpoints);
        ProgressEndpoints.Map(endpoints);
        SubmissionEndpoints.Map(endpoints);
        SessionEndpoints.Map(endpoints);
        QuestionEndpoints.Map(endpoints);
        StoppedStepEndpoints.Map(endpoints);
        HistoryEndpoints.Map(endpoints);
    }
}
