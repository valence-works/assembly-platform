using AssemblyPlatform.Data;
using AssemblyPlatform.Organizations.Contracts;
using AssemblyPlatform.Work.Contracts;
using Microsoft.Extensions.Options;

namespace AssemblyPlatform.Agents;

/// <summary>Everything an agent needs to start.</summary>
internal sealed record PreparedWork(
    SessionBriefing Briefing,
    AgentProgram Program,
    Workspace Workspace,
    string Instructions) : IDisposable
{
    public void Dispose() => Workspace.Dispose();
}

/// <summary>Collects what an agent needs. An exception says what is missing, for the founder to read.</summary>
internal sealed class Preparation(
    IOptions<AgentSettings> settings,
    ISessionBriefings briefings,
    IOrganizationDirectory organizations,
    DatabasePassword databasePassword,
    Workspaces workspaces)
{
    public async Task<PreparedWork> PrepareAsync(ActiveSession session, CancellationToken cancellationToken)
    {
        var briefing = await briefings.FindAsync(session.Id, cancellationToken)
            ?? throw new InvalidOperationException("There is no such session.");
        var agent = await organizations.FindProfileAsync(session.AgentId, cancellationToken)
            ?? throw new InvalidOperationException("There is no such agent.");
        var program = FindProgram(agent.Program);
        await RefuseUnsafeAsync(program, cancellationToken);
        var repositories = await organizations.ListRepositoriesAsync(briefing.ProjectId, cancellationToken);
        var team = await organizations.ListAgentsAsync(briefing.ProjectId, cancellationToken);
        var workspace = await workspaces.OpenAsync(session.Id, briefing, repositories, cancellationToken);
        var instructions = Agents.Instructions.Write(briefing, agent, team, workspace.Repositories);
        return new PreparedWork(briefing, program, workspace, instructions);
    }

    private async Task RefuseUnsafeAsync(AgentProgram program, CancellationToken cancellationToken)
    {
        if (program.Image is null != program.WithoutContainer)
        {
            throw new InvalidOperationException(
                $"Give \"{program.Name}\" an image to run in, or set WithoutContainer. See docs/agents.md.");
        }

        if (program.Image is not null && !await databasePassword.IsNeededAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                "Assembly's database lets anyone in without the right password, so an agent could change every "
                + "decision. Change \"trust\" to \"scram-sha-256\" in PostgreSQL's pg_hba.conf.");
        }
    }

    private AgentProgram FindProgram(string? name) =>
        name is null
            ? settings.Value.Programs[0]
            : settings.Value.Programs.Find(program => program.Name == name)
                ?? throw new InvalidOperationException(
                    $"This agent runs on \"{name}\", which is not set up on this server.");
}
