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
    public async Task A_rolled_back_record_is_not_found_again_by_a_retry()
    {
        const long id = 1000;
        await InScopeAsync(async scope =>
        {
            var context = scope.GetRequiredService<QueueDbContext>();
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                scope.GetRequiredService<DatabaseTransaction>().RunAsync<bool>(
                    async () =>
                    {
                        context.Add(new QueueItem { Id = id, Kind = StepKind, SubjectId = Guid.NewGuid() });
                        await context.SaveChangesAsync();
                        throw new InvalidOperationException("The change failed.");
                    },
                    default));

            Assert.Null(await context.Items.FindAsync(id));
            return true;
        });
    }

    [Fact]
    public async Task A_failed_step_is_kept_with_its_error_and_tried_again_later()
    {
        var subject = Guid.NewGuid();
        await EnqueueAsync(subject);
        handler.Failure = new InvalidOperationException("GitHub is down.");
        var failedAfter = DateTimeOffset.UtcNow;

        Assert.True(await ProcessNextAsync());

        var item = await InScopeAsync(scope => scope.GetRequiredService<QueueDbContext>().Items.SingleAsync());
        Assert.Equal(subject, item.SubjectId);
        Assert.Equal(1, item.Attempts);
        Assert.Equal("GitHub is down.", item.LastError);
        Assert.True(item.AvailableAt >= failedAfter.AddSeconds(1), "The next attempt does not wait.");

        handler.Failure = null;
        await SetDueAsync(DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.False(await ProcessNextAsync(), "The step ran before it was due.");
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

    [Fact]
    public async Task A_step_queued_again_after_its_last_attempt_runs()
    {
        var subject = Guid.NewGuid();
        await EnqueueAsync(subject);
        await InScopeAsync(scope => scope.GetRequiredService<QueueDbContext>().Items
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.Attempts, WorkQueue.MaximumAttempts)));
        Assert.False(await ProcessNextAsync());

        await EnqueueAsync(subject);

        Assert.True(await ProcessNextAsync());
        Assert.Equal(subject, Assert.Single(handler.Handled));
    }

    [Fact]
    public async Task A_waiting_step_queued_again_does_not_run_before_the_new_change_is_saved()
    {
        await EnqueueAsync(Guid.NewGuid());
        var subject = await InScopeAsync(scope =>
            scope.GetRequiredService<QueueDbContext>().Items.Select(item => item.SubjectId).SingleAsync());

        await InScopeAsync(scope => scope.GetRequiredService<DatabaseTransaction>().RunAsync(
            async () =>
            {
                await scope.GetRequiredService<WorkQueue>().EnqueueAsync(StepKind, subject, default);
                Assert.False(await ProcessNextAsync());
                return true;
            },
            default));

        Assert.True(await ProcessNextAsync());
    }

    [Fact]
    public async Task A_change_to_a_subject_can_queue_its_step_again_while_a_worker_waits_for_that_subject()
    {
        var subject = Guid.NewGuid();
        await EnqueueAsync(subject);

        var worker = await InScopeAsync(scope => scope.GetRequiredService<DatabaseTransaction>().RunExclusiveAsync(
            subject,
            async () =>
            {
                var waiting = ProcessNextAsync();
                await Task.Delay(200);
                await scope.GetRequiredService<WorkQueue>().EnqueueAsync(StepKind, subject, default);
                return waiting;
            },
            default));

        Assert.True(await worker);
        Assert.Equal(subject, Assert.Single(handler.Handled));
    }

    [Theory]
    [InlineData(true, "Lost the connection.")]
    [InlineData(false, "Bad character \0 in the output.")]
    public async Task Every_kind_of_failure_is_recorded(bool losesConnection, string error)
    {
        await EnqueueAsync(Guid.NewGuid());

        await InScopeAsync(async scope =>
        {
            handler.BeforeFailure = losesConnection
                ? () => scope.GetRequiredService<DatabaseConnection>().Value.CloseAsync()
                : () => Task.CompletedTask;
            handler.Failure = new InvalidOperationException(error);
            return await scope.GetRequiredService<QueueProcessor>().ProcessNextAsync(default);
        });

        var item = await InScopeAsync(scope => scope.GetRequiredService<QueueDbContext>().Items.SingleAsync());
        Assert.Equal(1, item.Attempts);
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

    private Task<int> MakeDueAsync() => SetDueAsync(DateTimeOffset.UtcNow.AddMinutes(-1));

    private Task<int> SetDueAsync(DateTimeOffset time) =>
        InScopeAsync(scope => scope.GetRequiredService<QueueDbContext>().Items
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.AvailableAt, time)));

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    private sealed class RecordingHandler : IQueueHandler
    {
        public ConcurrentBag<Guid> Handled { get; } = [];
        public Exception? Failure { get; set; }
        public Func<Task> BeforeFailure { get; set; } = () => Task.CompletedTask;
        public string Kind => StepKind;

        public async Task HandleAsync(Guid subjectId, CancellationToken cancellationToken)
        {
            if (Failure is not null)
            {
                await BeforeFailure();
                throw Failure;
            }

            Handled.Add(subjectId);
        }
    }
}
