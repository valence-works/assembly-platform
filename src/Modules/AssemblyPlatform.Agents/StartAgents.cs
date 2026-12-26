using AssemblyPlatform.Data;
using AssemblyPlatform.Work.Contracts;
using Microsoft.Extensions.Options;

namespace AssemblyPlatform.Agents;

/// <summary>Starts an agent for every session that has none, whether it is new or lost its agent in a restart.</summary>
internal sealed class StartAgents(
    IOptions<AgentSettings> settings,
    ISessionBriefings briefings,
    AgentRuns runs) : IPeriodicCheck
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        if (settings.Value.Programs.Count > 0)
        {
            await runs.RemoveLeftoversAsync(settings.Value.WorkspaceFolder);
            (await briefings.ListActiveAsync(cancellationToken)).ForEach(runs.Start);
        }
    }
}
