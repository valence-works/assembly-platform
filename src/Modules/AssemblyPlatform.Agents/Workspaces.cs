using System.Collections.Concurrent;
using AssemblyPlatform.Organizations.Contracts;
using AssemblyPlatform.Repositories.Contracts;
using AssemblyPlatform.Work.Contracts;
using Microsoft.Extensions.Options;

namespace AssemblyPlatform.Agents;

/// <summary>A folder that one agent has to itself until this is disposed.</summary>
internal sealed class Workspace(string folder, SemaphoreSlim gate) : IDisposable
{
    public string Folder => folder;

    /// <summary>The repositories in it by the name of their folder. A single one is the workspace itself.</summary>
    public required IReadOnlyDictionary<string, ProjectRepository> Repositories { get; init; }

    public void Dispose() => gate.Release();
}

/// <summary>
/// Everyone who builds the same task gets the same workspace, one after the other, so whoever takes over finds
/// what the one before had not committed yet. Every other session gets its own, so a reviewer cannot touch
/// what it reviews.
/// </summary>
internal sealed class Workspaces(IOptions<AgentSettings> settings, ISourceCode sourceCode)
{
    private readonly ConcurrentDictionary<string, SemaphoreSlim> gates = new();

    /// <summary>Waits until the agent that had this workspace before has stopped.</summary>
    public async Task<Workspace> OpenAsync(
        Guid sessionId,
        SessionBriefing briefing,
        IReadOnlyList<ProjectRepository> repositories,
        CancellationToken cancellationToken)
    {
        var folder = briefing is { Purpose: SessionPurpose.Build, TaskId: { } taskId }
            ? Path.Combine(settings.Value.WorkspaceFolder, "tasks", taskId.ToString())
            : Path.Combine(settings.Value.WorkspaceFolder, "sessions", sessionId.ToString());
        var gate = gates.GetOrAdd(folder, _ => new SemaphoreSlim(1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            return new Workspace(folder, gate)
            {
                Repositories = await FillAsync(folder, briefing, repositories, cancellationToken),
            };
        }
        catch
        {
            gate.Release();
            throw;
        }
    }

    private async Task<Dictionary<string, ProjectRepository>> FillAsync(
        string folder,
        SessionBriefing briefing,
        IReadOnlyList<ProjectRepository> repositories,
        CancellationToken cancellationToken)
    {
        if (briefing.Purpose is SessionPurpose.Assign or SessionPurpose.RaiseCap)
        {
            Directory.CreateDirectory(folder);
            return [];
        }

        var used = briefing.RepositoryId is { } repositoryId
            ? repositories.Where(repository => repository.Id == repositoryId).ToList()
            : [.. repositories];
        if (used.Count == 0)
        {
            throw new InvalidOperationException("The repository of this outcome is no longer part of the project.");
        }

        var named = used.Count == 1
            ? new Dictionary<string, ProjectRepository> { ["."] = used[0] }
            : NameFolders(used);
        foreach (var (name, repository) in named)
        {
            var target = Path.GetFullPath(Path.Combine(folder, name));
            if (!Directory.Exists(target))
            {
                await sourceCode.CopyToAsync(repository, FindVersion(briefing), target, cancellationToken);
            }
        }

        return named;
    }

    /// <summary>The newest version of the task itself, or else the approved work it builds on.</summary>
    private static string? FindVersion(SessionBriefing briefing) =>
        briefing.Tasks.SingleOrDefault(task => task.Id == briefing.TaskId)?.Versions is [.., var newest]
            ? newest.Commit
            : briefing.StartCommit;

    /// <summary>Named after the address, followed by its id when two would get the same name.</summary>
    private static Dictionary<string, ProjectRepository> NameFolders(List<ProjectRepository> repositories)
    {
        var named = new Dictionary<string, ProjectRepository>(StringComparer.OrdinalIgnoreCase);
        foreach (var repository in repositories)
        {
            var name = Path.GetFileNameWithoutExtension(new Uri(repository.Url).AbsolutePath.TrimEnd('/'));
            var isUsable = name.Length > 0 && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
            name = isUsable ? name : "repository";
            named.Add(named.ContainsKey(name) ? $"{name}-{repository.Id}" : name, repository);
        }

        return named;
    }
}
