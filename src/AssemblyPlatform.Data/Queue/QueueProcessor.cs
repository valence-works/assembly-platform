using Microsoft.Extensions.Logging;

namespace AssemblyPlatform.Data.Queue;

public sealed partial class QueueProcessor(
    WorkQueue queue,
    DatabaseTransaction transaction,
    IEnumerable<IQueueHandler> handlers,
    ILogger<QueueProcessor> logger)
{
    /// <summary>Runs the next due step. Returns false when nothing is due, or another worker just took it.</summary>
    public async Task<bool> ProcessNextAsync(CancellationToken cancellationToken)
    {
        QueueItem? item = null;
        try
        {
            return await transaction.RunAsync(
                async () =>
                {
                    item = await TakeNextAsync(cancellationToken);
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

    /// <summary>
    /// Steps about the same subject wait for each other and for requests about it. The lock comes before the
    /// queue item, the same order as in a request that changes a subject and then queues a step for it.
    /// </summary>
    private async Task<QueueItem?> TakeNextAsync(CancellationToken cancellationToken)
    {
        if (await queue.FindNextSubjectAsync(cancellationToken) is not { } subjectId)
        {
            return null;
        }

        await transaction.LockAsync(subjectId, cancellationToken);
        return await queue.TakeAsync(subjectId, cancellationToken);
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
