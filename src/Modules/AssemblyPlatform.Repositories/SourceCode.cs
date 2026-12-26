using System.Collections.Concurrent;
using AssemblyPlatform.Organizations.Contracts;
using AssemblyPlatform.Repositories.Contracts;
using Microsoft.Extensions.Options;

namespace AssemblyPlatform.Repositories;

/// <remarks>
/// Never run git inside a workspace that an agent has worked in: its configuration can make git run any program.
/// Fetching runs nothing of it, but follows its links to other code on this machine. That is why code from a
/// container is served by git inside that container.
/// </remarks>
internal sealed class SourceCode(IOptions<RepositorySettings> settings, GitHub gitHub) : ISourceCode
{
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> locks = new();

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

    public async Task<string?> KeepAsync(
        Guid repositoryId,
        CodeLocation workspace,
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
                    [
                        "fetch", "--quiet", "--no-tags", "--upload-pack", workspace.Server ?? "git-upload-pack",
                        workspace.Folder, $"+{commit}:{KeptVersion(commit)}",
                    ],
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

    /// <summary>Puts a kept version on a branch, but never over something else that is there.</summary>
    public Task PushAsync(
        ProjectRepository repository,
        string commit,
        string branch,
        CancellationToken cancellationToken) =>
        RunExclusiveAsync(
            repository.Id,
            async copy =>
            {
                if (!Directory.Exists(copy)
                    || !(await Git.TryRunAsync(
                        copy, ["rev-parse", "--verify", "--quiet", KeptVersion(commit)], cancellationToken)).Succeeded)
                {
                    throw new RepositoryException("Assembly no longer has this version, so it cannot deliver it.");
                }

                await Git.RunAsync(
                    copy,
                    ["push", "--quiet", repository.Url, $"{KeptVersion(commit)}:refs/heads/{branch}"],
                    cancellationToken,
                    gitHub.AllowGit(repository.Url));
                return true;
            },
            cancellationToken);

    /// <summary>Whether the newest code of the repository contains this version.</summary>
    public Task<bool> IsMergedAsync(
        ProjectRepository repository,
        string commit,
        CancellationToken cancellationToken) =>
        RunExclusiveAsync(
            repository.Id,
            async copy =>
            {
                await UpdateAsync(repository, copy, cancellationToken);
                return (await Git.TryRunAsync(
                    copy, ["merge-base", "--is-ancestor", commit, "HEAD"], cancellationToken)).Succeeded;
            },
            cancellationToken);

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

        return (await Git.TryRunAsync(copy, ["merge-base", "HEAD", commit], cancellationToken)).Succeeded;
    }

    /// <summary>
    /// Refuses an empty repository, because GitHub would make the first branch that arrives the default one, and
    /// a result would be in place without anybody merging it.
    /// </summary>
    private async Task UpdateAsync(
        ProjectRepository repository,
        string copy,
        CancellationToken cancellationToken)
    {
        await FetchAsync(repository, copy, cancellationToken);
        if (!(await Git.TryRunAsync(copy, ["rev-parse", "--verify", "--quiet", "HEAD"], cancellationToken)).Succeeded)
        {
            throw new RepositoryException("This repository is empty. Add a first commit to it.");
        }
    }

    private async Task FetchAsync(
        ProjectRepository repository,
        string copy,
        CancellationToken cancellationToken)
    {
        var access = gitHub.AllowGit(repository.Url);
        if (Directory.Exists(copy))
        {
            // The repository may have moved since.
            await Git.RunAsync(copy, ["remote", "set-url", "origin", repository.Url], cancellationToken);
            await Git.RunAsync(
                copy,
                ["fetch", "--quiet", "--prune", "origin", "+refs/heads/*:refs/heads/*"],
                cancellationToken,
                access);
            await FollowDefaultBranchAsync(copy, access, cancellationToken);
            return;
        }

        var unfinished = PrepareUnfinished(copy);
        await Git.RunAsync(
            Path.GetDirectoryName(copy)!,
            ["clone", "--quiet", "--bare", repository.Url, unfinished],
            cancellationToken,
            access);
        Directory.Move(unfinished, copy);
    }

    /// <summary>Fetching does not notice a renamed default branch, and the copy would then look empty.</summary>
    private static async Task FollowDefaultBranchAsync(
        string copy,
        Dictionary<string, string> access,
        CancellationToken cancellationToken)
    {
        const string start = "ref: ";
        var head = await Git.RunAsync(copy, ["ls-remote", "--symref", "origin", "HEAD"], cancellationToken, access);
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
            return await action(Path.Combine(settings.Value.Folder, $"{repositoryId}.git"));
        }
        finally
        {
            gate.Release();
        }
    }
}
