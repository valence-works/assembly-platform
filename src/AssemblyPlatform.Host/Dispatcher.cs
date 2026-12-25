using AssemblyPlatform.Data.Queue;

namespace AssemblyPlatform.Host;

/// <summary>Runs queued steps, each in its own short scope so a shell reload never waits long.</summary>
internal sealed partial class Dispatcher(PlatformShell shell, ILogger<Dispatcher> logger) : BackgroundService
{
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (!await TryProcessNextAsync(stoppingToken))
            {
                await Task.Delay(IdleDelay, stoppingToken);
            }
        }
    }

    private async Task<bool> TryProcessNextAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = await shell.BeginScopeAsync(cancellationToken);
            var processor = scope.ServiceProvider.GetRequiredService<QueueProcessor>();
            return await processor.ProcessNextAsync(cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogQueueUnavailable(exception);
            return false;
        }
    }

    [LoggerMessage(LogLevel.Error, "The queue could not be read. Trying again shortly.")]
    private partial void LogQueueUnavailable(Exception exception);
}
