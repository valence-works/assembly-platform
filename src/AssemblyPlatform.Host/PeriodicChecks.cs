using AssemblyPlatform.Data;

namespace AssemblyPlatform.Host;

/// <summary>Runs every module's periodic checks. One that fails is tried again next time.</summary>
internal sealed partial class PeriodicChecks(PlatformShell shell, ILogger<PeriodicChecks> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunAllAsync(stoppingToken);
        }
    }

    private async Task RunAllAsync(CancellationToken cancellationToken)
    {
        await using var scope = await shell.BeginScopeAsync(cancellationToken);
        foreach (var check in scope.ServiceProvider.GetServices<IPeriodicCheck>())
        {
            try
            {
                await check.RunAsync(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                LogCheckFailed(exception, check.GetType().Name);
            }
        }
    }

    [LoggerMessage(LogLevel.Error, "The check {Check} failed. Trying again shortly.")]
    private partial void LogCheckFailed(Exception exception, string check);
}
