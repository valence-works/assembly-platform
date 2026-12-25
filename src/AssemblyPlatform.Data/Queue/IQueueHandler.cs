namespace AssemblyPlatform.Data.Queue;

/// <summary>
/// Runs one kind of step. A step must be short: it runs inside a database transaction,
/// so it may start an agent but never wait for one.
/// </summary>
public interface IQueueHandler
{
    string Kind { get; }

    Task HandleAsync(Guid subjectId, CancellationToken cancellationToken);
}
