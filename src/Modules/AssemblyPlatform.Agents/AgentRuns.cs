using System.Collections.Concurrent;
using System.Security.Cryptography;
using AssemblyPlatform.Repositories.Contracts;
using AssemblyPlatform.Work.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AssemblyPlatform.Agents;

/// <summary>What an agent may speak for, found by the key it got when it started.</summary>
/// <param name="SessionId">The session it works in.</param>
/// <param name="Briefing">What it was told.</param>
/// <param name="Workspace">The folder it works in, on this machine.</param>
/// <param name="Code">Where to get what it commits.</param>
internal sealed record SignedInAgent(
    Guid SessionId,
    SessionBriefing Briefing,
    Workspace Workspace,
    CodeLocation Code);

/// <summary>
/// The agents that run right now. Lives in memory only: after a restart none of them does, and
/// <see cref="StartAgents"/> starts them again.
/// </summary>
internal sealed partial class AgentRuns(IServiceScopeFactory scopes, ILogger<AgentRuns> logger) : IAsyncDisposable
{
    private readonly ConcurrentDictionary<Guid, Task> running = new();
    private readonly ConcurrentDictionary<string, SignedInAgent> signedIn = new();
    private readonly CancellationTokenSource stopping = new();
    private bool hasRemovedLeftovers;

    /// <summary>Once, before the first agent starts, ends those of an Assembly that was killed.</summary>
    public async Task RemoveLeftoversAsync(AgentSettings settings)
    {
        if (!hasRemovedLeftovers && settings.Programs.Exists(program => program.Image is not null))
        {
            await AgentContainer.RemoveLeftoversAsync(settings.WorkspaceFolder);
        }

        hasRemovedLeftovers = true;
    }

    /// <summary>Starts an agent for this session unless one already runs, and does not wait for it.</summary>
    public void Start(ActiveSession session)
    {
        if (!stopping.IsCancellationRequested && !IsRunning(session.Id))
        {
            // Added before it can finish, so that finishing always finds it to remove.
            var start = new TaskCompletionSource();
            running[session.Id] = RunAsync(session, start.Task);
            start.SetResult();
        }
    }

    public bool IsRunning(Guid sessionId) => running.ContainsKey(sessionId);

    /// <summary>Lets an agent speak for its session until the result is disposed.</summary>
    public (string Key, IDisposable SignOut) SignIn(SignedInAgent agent)
    {
        var key = RandomNumberGenerator.GetHexString(64);
        signedIn[key] = agent;
        return (key, new SignOut(() => signedIn.TryRemove(key, out _)));
    }

    public SignedInAgent? Find(string key) => signedIn.GetValueOrDefault(key);

    /// <summary>Stops every agent. Their sessions stay active, so they go on after a restart.</summary>
    public async ValueTask DisposeAsync()
    {
        await stopping.CancelAsync();
        await Task.WhenAll(running.Values);
        stopping.Dispose();
    }

    private async Task RunAsync(ActiveSession session, Task start)
    {
        await start.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AgentRun>().RunAsync(session, stopping.Token);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // Assembly stops. The session stays active.
        }
        catch (Exception exception)
        {
            LogRunFailed(session.Id, exception);
        }
        finally
        {
            running.TryRemove(session.Id, out _);
        }
    }

    [LoggerMessage(LogLevel.Error, "Session {SessionId} could not be reported about. It will be started again.")]
    private partial void LogRunFailed(Guid sessionId, Exception exception);

    private sealed class SignOut(Action action) : IDisposable
    {
        public void Dispose() => action();
    }
}
