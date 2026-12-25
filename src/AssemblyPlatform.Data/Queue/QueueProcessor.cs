using Microsoft.Extensions.Logging;

namespace AssemblyPlatform.Data.Queue;

public sealed partial class QueueProcessor(
    WorkQueue queue,
    DatabaseTransaction transaction,
    IEnumerable<IQueueHandler> handlers,
    ILogger<QueueProcessor> logger)
{
    /// <summary>Runs the next due step. Returns false when nothing is due.</summary>
    public async Task<bool> ProcessNextAsync(CancellationToken cancellationToken)
    {
        QueueItem? item = null;
        try
        {
            return await transaction.RunAsync(
                async () =>
                {
                    item = await queue.TakeAsync(cancellationToken);
                    if (item is null)
                    {
                        return false;
                    }

                    await HandlerFor(item).HandleAsync(item.SubjectId, cancellationToken);
                    return true;
                },
                cancellationToken);
        }
        catch (Exception exception) when (item is not null && !cancellationToken.IsCancellationRequested)
        {
            LogStepFailed(exception, item.Kind, item.SubjectId, item.Attempts + 1);
            await RecordFailureAsync(item, exception, cancellationToken);
            return true;
        }
    }

    /// <summary>A new transaction also reopens the connection if losing it is what failed the step.</summary>
    private Task<bool> RecordFailureAsync(QueueItem item, Exception exception, CancellationToken cancellationToken) =>
        transaction.RunAsync(
            async () =>
            {
                await queue.RecordFailureAsync(item, exception.Message, cancellationToken);
                return true;
            },
            cancellationToken);

    private IQueueHandler HandlerFor(QueueItem item) =>
        handlers.SingleOrDefault(handler => handler.Kind == item.Kind)
        ?? throw new InvalidOperationException($"No handler is registered for '{item.Kind}'.");

    [LoggerMessage(LogLevel.Error, "Step {Kind} for {SubjectId} failed on attempt {Attempt}")]
    private partial void LogStepFailed(Exception exception, string kind, Guid subjectId, int attempt);
}
