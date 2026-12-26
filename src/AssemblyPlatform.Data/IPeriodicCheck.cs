namespace AssemblyPlatform.Data;

/// <summary>
/// Looks for what no change announces, such as an agent that went quiet. The background worker runs every
/// check a few times a minute.
/// </summary>
public interface IPeriodicCheck
{
    Task RunAsync(CancellationToken cancellationToken);
}
