using AssemblyPlatform.Work.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AssemblyPlatform.Repositories;

/// <summary>
/// Goes past every reviewed result, one round at a time, beside the other periodic checks because git and
/// GitHub can be slow. A result is looked at when it is new or its goal changed, and once in a while after that.
/// </summary>
internal sealed partial class DeliveryRounds(
    IServiceScopeFactory scopes,
    IOptions<RepositorySettings> settings,
    ILogger<DeliveryRounds> logger) : IAsyncDisposable
{
    private readonly CancellationTokenSource stopping = new();
    private Dictionary<(Guid OutcomeId, string Commit, DeliveryGoal Goal), DateTimeOffset> lookedAt = [];
    private Task round = Task.CompletedTask;

    /// <summary>Starts a round unless the one before still goes on, and does not wait for it.</summary>
    public void Start()
    {
        if (round.IsCompleted && !stopping.IsCancellationRequested)
        {
            round = Task.Run(RunAsync, CancellationToken.None);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await stopping.CancelAsync();
        await round;
        stopping.Dispose();
    }

    private async Task RunAsync()
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var results = await scope.ServiceProvider.GetRequiredService<IDeliveries>().ListAsync(stopping.Token);
            var remembered = lookedAt;
            lookedAt = [];
            foreach (var result in results)
            {
                var key = (result.OutcomeId, result.Commit, result.Goal);
                if (remembered.TryGetValue(key, out var last)
                    && DateTimeOffset.UtcNow - last < settings.Value.CheckInterval)
                {
                    lookedAt[key] = last;
                    continue;
                }

                await DeliverAsync(result.OutcomeId);
                lookedAt[key] = DateTimeOffset.UtcNow;
            }
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // Assembly stops. Everything needed to go on is in the database, in git and on GitHub.
        }
        catch (Exception exception)
        {
            LogRoundFailed(exception);
        }
    }

    /// <summary>In a scope of its own, so that one that fails does not get in the way of the others.</summary>
    private async Task DeliverAsync(Guid outcomeId)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<DeliverResult>().RunAsync(outcomeId, stopping.Token);
        }
        catch (Exception exception) when (!stopping.IsCancellationRequested)
        {
            LogDeliveryFailed(outcomeId, exception);
        }
    }

    [LoggerMessage(LogLevel.Error, "The results could not be looked at. Trying again shortly.")]
    private partial void LogRoundFailed(Exception exception);

    [LoggerMessage(LogLevel.Error, "The result of outcome {OutcomeId} could not be delivered. Trying again later.")]
    private partial void LogDeliveryFailed(Guid outcomeId, Exception exception);
}
