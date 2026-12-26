using System.Net;
using System.Net.Http.Json;

namespace AssemblyPlatform.IntegrationTests;

public sealed class OrganizationTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    private readonly HttpClient client = platform.CreateFounder();

    [Fact]
    public async Task Repeating_a_create_request_makes_one_organization()
    {
        var id = Guid.NewGuid();

        var first = await CreateAsync(id, "Harbor");
        var second = await CreateAsync(id, "Harbor");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Single((await ListAsync())!, organization => organization.Id == id);
    }

    [Fact]
    public async Task Reusing_an_id_for_another_name_is_refused()
    {
        var id = Guid.NewGuid();
        await CreateAsync(id, "Harbor");

        Assert.Equal(HttpStatusCode.Conflict, (await CreateAsync(id, "Lighthouse")).StatusCode);
    }

    [Fact]
    public async Task A_name_longer_than_200_characters_is_refused() =>
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await CreateAsync(Guid.NewGuid(), new string('a', 201))).StatusCode);

    private Task<HttpResponseMessage> CreateAsync(Guid id, string name) =>
        client.PutAsJsonAsync($"api/organizations/{id}", new { name });

    private Task<List<OrganizationView>?> ListAsync() =>
        client.GetFromJsonAsync<List<OrganizationView>>("api/organizations");

    private sealed record OrganizationView(Guid Id, string Name);
}
