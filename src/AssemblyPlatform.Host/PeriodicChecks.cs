using AssemblyPlatform.Data;

namespace AssemblyPlatform.Host;

/// <summary>Runs every module's periodic checks. When one fails, all are tried again next time.</summary>
internal sealed partial class PeriodicChecks(PlatformShell shell, ILogger<PeriodicChecks> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await RunAllAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                LogChecksFailed(exception);
            }
        }
    }

    private async Task RunAllAsync(CancellationToken cancellationToken)
    {
        await using var scope = await shell.BeginScopeAsync(cancellationToken);
        foreach (var check in scope.ServiceProvider.GetServices<IPeriodicCheck>())
        {
            await check.RunAsync(cancellationToken);
        }
    }

    [LoggerMessage(LogLevel.Error, "A periodic check failed. Trying again shortly.")]
    private partial void LogChecksFailed(Exception exception);
}
