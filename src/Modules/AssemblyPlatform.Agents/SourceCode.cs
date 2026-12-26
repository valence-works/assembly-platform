using System.Collections.Concurrent;
using AssemblyPlatform.Organizations.Contracts;
using Microsoft.Extensions.Options;

namespace AssemblyPlatform.Agents;

/// <summary>
/// Assembly's own copy of every repository. It holds each submitted version, so none is lost with a workspace,
/// and agents never see where it came from or how to get in.
/// </summary>
/// <remarks>
/// Never run git inside a workspace that an agent has worked in: its configuration can make git run any program.
/// Fetching from it is safe.
/// </remarks>
internal sealed class SourceCode(IOptions<AgentSettings> settings)
{
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> locks = new();

    /// <summary>Makes a new workspace.</summary>
    /// <param name="repository">What to work on.</param>
    /// <param name="commit">The submitted version to start from, or null for the newest code of the repository.</param>
    /// <param name="folder">Where to put it. Exists only once it is complete.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    public Task CopyToAsync(
        ProjectRepository repository,
        string? commit,
        string folder,
        CancellationToken cancellationToken) =>
        RunExclusiveAsync(
            repository.Id,
            async copy =>
            {
                await UpdateAsync(repository, copy, cancellationToken);

                // Without hard links, because an agent could change the files behind them.
                var unfinished = PrepareUnfinished(folder);
                await Git.RunAsync(copy, ["clone", "--quiet", "--no-hardlinks", copy, unfinished], cancellationToken);
                if (commit is not null)
                {
                    await Git.RunAsync(
                        unfinished, ["fetch", "--quiet", "origin", KeptVersion(commit)], cancellationToken);
                    await Git.RunAsync(
                        unfinished, ["checkout", "--quiet", "--detach", commit], cancellationToken);
                }

                await Git.RunAsync(unfinished, ["config", "user.name", "Assembly agent"], cancellationToken);
                await Git.RunAsync(
                    unfinished, ["config", "user.email", "agent@assembly.invalid"], cancellationToken);
                await Git.RunAsync(unfinished, ["remote", "remove", "origin"], cancellationToken);
                Directory.Move(unfinished, folder);
                return true;
            },
            cancellationToken);

    /// <summary>
    /// Takes a commit out of a workspace and keeps it. Returns why it cannot be a version of this work, or null
    /// when it can.
    /// </summary>
    /// <param name="repositoryId">What the workspace is a copy of.</param>
    /// <param name="folder">The workspace.</param>
    /// <param name="commit">The commit to keep.</param>
    /// <param name="startCommit">The approved version it has to build on, or null when there is none yet.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    public async Task<string?> KeepAsync(
        Guid repositoryId,
        string folder,
        string commit,
        string? startCommit,
        CancellationToken cancellationToken)
    {
        // Also keeps the text from being read as an option of git.
        if (commit.Length != 40 || !commit.All(char.IsAsciiHexDigitLower))
        {
            return "Name the commit by its full hash of 40 lowercase characters.";
        }

        return await RunExclusiveAsync(
            repositoryId,
            async copy =>
            {
                var fetched = await Git.TryRunAsync(
                    copy,
                    ["fetch", "--quiet", "--no-tags", folder, $"+{commit}:{KeptVersion(commit)}"],
                    cancellationToken);
                if (!fetched.Succeeded)
                {
                    return "That commit is not in your workspace. Commit your work first.";
                }

                return await BuildsOnAsync(copy, commit, startCommit, cancellationToken)
                    ? null
                    : "That commit does not build on the version you started from.";
            },
            cancellationToken);
    }

    /// <summary>The first version only has to share history with the repository, which may have moved on.</summary>
    private static async Task<bool> BuildsOnAsync(
        string copy,
        string commit,
        string? startCommit,
        CancellationToken cancellationToken)
    {
        if (startCommit is not null)
        {
            return (await Git.TryRunAsync(
                copy, ["merge-base", "--is-ancestor", startCommit, commit], cancellationToken)).Succeeded;
        }

        var hasHistory = await Git.TryRunAsync(copy, ["rev-parse", "--verify", "--quiet", "HEAD"], cancellationToken);
        return !hasHistory.Succeeded
            || (await Git.TryRunAsync(copy, ["merge-base", "HEAD", commit], cancellationToken)).Succeeded;
    }

    private static async Task UpdateAsync(
        ProjectRepository repository,
        string copy,
        CancellationToken cancellationToken)
    {
        if (Directory.Exists(copy))
        {
            await Git.RunAsync(
                copy, ["fetch", "--quiet", "--prune", "origin", "+refs/heads/*:refs/heads/*"], cancellationToken);
            await FollowDefaultBranchAsync(copy, cancellationToken);
            return;
        }

        var unfinished = PrepareUnfinished(copy);
        await Git.RunAsync(
            Path.GetDirectoryName(copy)!, ["clone", "--quiet", "--bare", repository.Url, unfinished], cancellationToken);
        Directory.Move(unfinished, copy);
    }

    /// <summary>Fetching does not notice a renamed default branch, and the copy would then look empty.</summary>
    private static async Task FollowDefaultBranchAsync(string copy, CancellationToken cancellationToken)
    {
        const string start = "ref: ";
        var head = await Git.RunAsync(copy, ["ls-remote", "--symref", "origin", "HEAD"], cancellationToken);
        if (head.StartsWith(start, StringComparison.Ordinal))
        {
            await Git.RunAsync(copy, ["symbolic-ref", "HEAD", head[start.Length..head.IndexOf('\t')]], cancellationToken);
        }
    }

    /// <summary>Clears what an interrupted attempt left behind.</summary>
    private static string PrepareUnfinished(string folder)
    {
        var unfinished = $"{folder}.unfinished";
        Directory.CreateDirectory(Path.GetDirectoryName(folder)!);
        if (Directory.Exists(unfinished))
        {
            Directory.Delete(unfinished, recursive: true);
        }

        return unfinished;
    }

    private static string KeptVersion(string commit) => $"refs/assembly/{commit}";

    private async Task<T> RunExclusiveAsync<T>(
        Guid repositoryId,
        Func<string, Task<T>> action,
        CancellationToken cancellationToken)
    {
        var gate = locks.GetOrAdd(repositoryId, _ => new SemaphoreSlim(1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            return await action(Path.Combine(settings.Value.WorkspaceFolder, "repositories", $"{repositoryId}.git"));
        }
        finally
        {
            gate.Release();
        }
    }
}
