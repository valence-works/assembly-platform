namespace AssemblyPlatform.Data;

/// <summary>
/// Looks for what no change announces, such as an agent that went quiet. The background worker runs every
/// check every few seconds, so a check must be cheap.
/// </summary>
public interface IPeriodicCheck
{
    Task RunAsync(CancellationToken cancellationToken);
}
