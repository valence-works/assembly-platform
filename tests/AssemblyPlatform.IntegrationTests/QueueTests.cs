using System.Collections.Concurrent;
using AssemblyPlatform.Data;
using AssemblyPlatform.Data.Queue;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AssemblyPlatform.IntegrationTests;

public sealed class QueueTests : IAsyncLifetime
{
    private const string StepKind = "test.step";

    private readonly TestDatabase database = new();
    private readonly RecordingHandler handler = new();
    private ServiceProvider services = null!;

    public async ValueTask InitializeAsync()
    {
        await database.CreateAsync();
        services = new ServiceCollection()
            .AddLogging()
            .AddAssemblyData(database.ConnectionString)
            .AddSingleton<IQueueHandler>(handler)
            .BuildServiceProvider();
        await InScopeAsync(async scope =>
        {
            await scope.GetRequiredService<QueueDbContext>().Database.MigrateAsync();
            return true;
        });
    }

    public async ValueTask DisposeAsync()
    {
        await services.DisposeAsync();
        await database.DisposeAsync();
    }

    [Fact]
    public async Task Many_workers_run_each_step_exactly_once()
    {
        var subjects = Enumerable.Range(0, 40).Select(_ => Guid.NewGuid()).ToList();
        foreach (var subject in subjects)
        {
            await EnqueueAsync(subject);
        }

        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => DrainAsync()));

        Assert.Equal(subjects.Order(), handler.Handled.Order());
    }

    [Fact]
    public async Task A_step_is_not_queued_when_the_change_that_caused_it_is_rolled_back()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => InScopeAsync(scope =>
            scope.GetRequiredService<DatabaseTransaction>().RunAsync<bool>(
                async () =>
                {
                    await scope.GetRequiredService<WorkQueue>().EnqueueAsync(StepKind, Guid.NewGuid(), default);
                    throw new InvalidOperationException("The change failed.");
                },
                default)));

        Assert.False(await ProcessNextAsync());
    }

    [Fact]
    public async Task A_failed_step_is_kept_with_its_error_and_tried_again_later()
    {
        var subject = Guid.NewGuid();
        await EnqueueAsync(subject);
        handler.Failure = new InvalidOperationException("GitHub is down.");

        Assert.True(await ProcessNextAsync());

        var item = await InScopeAsync(scope => scope.GetRequiredService<QueueDbContext>().Items.SingleAsync());
        Assert.Equal(subject, item.SubjectId);
        Assert.Equal(1, item.Attempts);
        Assert.Equal("GitHub is down.", item.LastError);
        Assert.True(item.AvailableAt > DateTimeOffset.UtcNow.AddSeconds(-1));

        handler.Failure = null;
        await MakeDueAsync();
        Assert.True(await ProcessNextAsync());
        Assert.Equal(subject, Assert.Single(handler.Handled));
    }

    [Fact]
    public async Task A_step_stops_being_tried_after_the_last_attempt()
    {
        await EnqueueAsync(Guid.NewGuid());
        handler.Failure = new InvalidOperationException("Always fails.");

        for (var attempt = 0; attempt < WorkQueue.MaximumAttempts; attempt++)
        {
            Assert.True(await ProcessNextAsync());
            await MakeDueAsync();
        }

        Assert.False(await ProcessNextAsync());
        Assert.Equal(1, await InScopeAsync(scope => scope.GetRequiredService<QueueDbContext>().Items.CountAsync()));
    }

    private Task<bool> EnqueueAsync(Guid subject) =>
        InScopeAsync(scope => scope.GetRequiredService<DatabaseTransaction>().RunAsync(
            async () =>
            {
                await scope.GetRequiredService<WorkQueue>().EnqueueAsync(StepKind, subject, default);
                return true;
            },
            default));

    private Task<bool> ProcessNextAsync() =>
        InScopeAsync(scope => scope.GetRequiredService<QueueProcessor>().ProcessNextAsync(default));

    private async Task DrainAsync()
    {
        bool ranStep;
        do
        {
            ranStep = await ProcessNextAsync();
        }
        while (ranStep);
    }

    private Task<int> MakeDueAsync() =>
        InScopeAsync(scope => scope.GetRequiredService<QueueDbContext>().Items
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.AvailableAt, DateTimeOffset.UtcNow.AddMinutes(-1))));

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    private sealed class RecordingHandler : IQueueHandler
    {
        public ConcurrentBag<Guid> Handled { get; } = [];
        public Exception? Failure { get; set; }
        public string Kind => StepKind;

        public Task HandleAsync(Guid subjectId, CancellationToken cancellationToken)
        {
            if (Failure is not null)
            {
                throw Failure;
            }

            Handled.Add(subjectId);
            return Task.CompletedTask;
        }
    }
}
