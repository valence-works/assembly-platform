using System.Net;
using System.Net.Http.Json;
using AssemblyPlatform.Data.Queue;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>A step of Assembly itself that keeps failing is not lost: the founder sees it and starts it again.</summary>
public sealed class StoppedStepTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    private const string Unknown = "test.unknown-step";

    [Fact]
    public async Task The_founder_sees_a_stopped_step_and_starts_it_again()
    {
        var team = await CreateTeamWithStoppedStepAsync();
        using var client = platform.CreateClient();
        var steps = $"api/organizations/{team.Organization}/stopped-steps";
        var stopped = Assert.Single(await ListAsync(client, steps));
        Assert.Equal((team.Outcome, "GitHub is down."), (stopped.OutcomeId, stopped.Error));

        var restarted = await client.PutAsync(
            $"{steps}/{stopped.Id}/restart", null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, restarted.StatusCode);
        Assert.Empty(await ListAsync(client, steps));
    }

    [Fact]
    public async Task Another_organization_neither_sees_nor_restarts_it()
    {
        var team = await CreateTeamWithStoppedStepAsync();
        using var client = platform.CreateClient();
        var stopped = Assert.Single(await ListAsync(client, $"api/organizations/{team.Organization}/stopped-steps"));
        var elsewhere = $"api/organizations/{Guid.NewGuid()}/stopped-steps";

        var restarted = await client.PutAsync(
            $"{elsewhere}/{stopped.Id}/restart", null, TestContext.Current.CancellationToken);

        Assert.Empty(await ListAsync(client, elsewhere));
        Assert.Equal(HttpStatusCode.NotFound, restarted.StatusCode);
    }

    private async Task<TestTeam> CreateTeamWithStoppedStepAsync()
    {
        var team = await TestTeam.CreateAsync(platform);
        await team.WaitForWorkerAsync();
        await team.UseAsync<QueueDbContext, int>(queue =>
        {
            queue.Add(new QueueItem
            {
                Kind = Unknown,
                SubjectId = team.Outcome,
                Attempts = WorkQueue.MaximumAttempts,
                LastError = "GitHub is down.",
            });
            return queue.SaveChangesAsync();
        });
        return team;
    }

    private static async Task<List<StoppedStepView>> ListAsync(HttpClient client, string path) =>
        (await client.GetFromJsonAsync<List<StoppedStepView>>(path, TestContext.Current.CancellationToken))!;

    private sealed record StoppedStepView(long Id, Guid OutcomeId, string? Error);
}
