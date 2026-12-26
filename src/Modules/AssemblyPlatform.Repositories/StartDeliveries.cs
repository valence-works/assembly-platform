using AssemblyPlatform.Data;

namespace AssemblyPlatform.Repositories;

internal sealed class StartDeliveries(DeliveryRounds rounds) : IPeriodicCheck
{
    public Task RunAsync(CancellationToken cancellationToken)
    {
        rounds.Start();
        return Task.CompletedTask;
    }
}
