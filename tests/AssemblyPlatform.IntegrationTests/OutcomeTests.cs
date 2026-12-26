using System.Net;
using System.Net.Http.Json;

namespace AssemblyPlatform.IntegrationTests;

public sealed class OutcomeTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    private static readonly TimeSpan WorkerDeadline = TimeSpan.FromSeconds(15);

    private readonly HttpClient client = platform.CreateFounder();

    [Fact]
    public async Task The_worker_hands_a_stated_outcome_to_the_lead()
    {
        var organization = await CreateOrganizationAsync();

        await StateAsync(organization, Guid.NewGuid(), "Customers can export their invoices");

        var deadline = DateTime.UtcNow + WorkerDeadline;
        var outcome = Assert.Single(await ListAsync(organization));
        while (outcome.State != "WaitingForPlan" && DateTime.UtcNow < deadline)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
            outcome = Assert.Single(await ListAsync(organization));
        }

        Assert.Equal("WaitingForPlan", outcome.State);
        Assert.Equal("Customers can export their invoices", outcome.Statement);
    }

    [Fact]
    public async Task Stating_the_same_outcome_many_times_at_once_records_it_once()
    {
        var organization = await CreateOrganizationAsync();
        var id = Guid.NewGuid();

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => StateAsync(organization, id, "Faster search")));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Accepted, response.StatusCode));
        Assert.Single(await ListAsync(organization));
    }

    [Fact]
    public async Task Repeating_a_request_with_an_all_zero_id_records_it_once()
    {
        var organization = await CreateOrganizationAsync();

        await StateAsync(organization, Guid.Empty, "Faster search");
        await StateAsync(organization, Guid.Empty, "Faster search");

        Assert.Equal(Guid.Empty, Assert.Single(await ListAsync(organization)).Id);
    }

    [Fact]
    public async Task Reusing_an_id_for_a_different_outcome_is_refused()
    {
        var organization = await CreateOrganizationAsync();
        var id = Guid.NewGuid();
        await StateAsync(organization, id, "Faster search");

        var response = await StateAsync(organization, id, "Slower search");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Faster search", Assert.Single(await ListAsync(organization)).Statement);
    }

    [Fact]
    public async Task An_unknown_organization_cannot_receive_an_outcome()
    {
        var response = await StateAsync(Guid.NewGuid(), Guid.NewGuid(), "Faster search");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("Faster\0search")]
    public async Task An_unusable_outcome_is_refused(string? statement)
    {
        var organization = await CreateOrganizationAsync();

        var response = await StateAsync(organization, Guid.NewGuid(), statement);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await ListAsync(organization));
    }

    private async Task<Guid> CreateOrganizationAsync()
    {
        var id = Guid.NewGuid();
        var response = await client.PutAsJsonAsync($"api/organizations/{id}", new { name = $"Team {id}" });
        response.EnsureSuccessStatusCode();
        return id;
    }

    private Task<HttpResponseMessage> StateAsync(Guid organization, Guid id, string? statement) =>
        client.PutAsJsonAsync($"api/organizations/{organization}/outcomes/{id}", new { projectId = organization, statement });

    private async Task<List<OutcomeView>> ListAsync(Guid organization) =>
        (await client.GetFromJsonAsync<List<OutcomeView>>($"api/organizations/{organization}/outcomes"))!;

    private sealed record OutcomeView(Guid Id, string Statement, string State);
}
