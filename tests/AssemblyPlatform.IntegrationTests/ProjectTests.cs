using System.Net;
using System.Net.Http.Json;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>An organization has several projects, and one team may work on more than one of them.</summary>
public sealed class ProjectTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    private readonly HttpClient client = platform.CreateFounder();

    [Fact]
    public async Task A_new_organization_can_start_with_one_team_and_one_project()
    {
        var organization = await CreateOrganizationAsync();

        var team = Assert.Single(await ListAsync<TeamView>(organization, "teams"));
        var project = Assert.Single(await ListAsync<ProjectView>(organization, "projects"));

        Assert.Equal("Harbor", project.Name);
        Assert.Equal(team.Id, project.TeamId);
    }

    [Fact]
    public async Task One_team_can_work_on_several_projects()
    {
        var organization = await CreateOrganizationAsync();
        var team = Guid.NewGuid();
        await PutAsync($"api/organizations/{organization}/teams/{team}", new { name = "Platform" });

        foreach (var name in new[] { "Billing", "Search" })
        {
            var response = await AddProjectAsync(organization, Guid.NewGuid(), name, team);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var projects = await ListAsync<ProjectView>(organization, "projects");
        Assert.Equal(["Billing", "Search"], projects.Where(p => p.TeamId == team).Select(p => p.Name));
    }

    [Fact]
    public async Task Repeating_a_request_adds_one_project_and_changing_it_is_refused()
    {
        var organization = await CreateOrganizationAsync();
        var project = Guid.NewGuid();

        await AddProjectAsync(organization, project, "Billing", organization);
        var repeated = await AddProjectAsync(organization, project, "Billing", organization);
        var changed = await AddProjectAsync(organization, project, "Search", organization);

        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.Single(await ListAsync<ProjectView>(organization, "projects"), p => p.Name == "Billing");
    }

    [Fact]
    public async Task A_team_or_project_of_another_organization_cannot_be_used()
    {
        var organization = await CreateOrganizationAsync();
        var other = await CreateOrganizationAsync();

        var project = await AddProjectAsync(organization, Guid.NewGuid(), "Billing", other);
        var outcome = await PutAsync(
            $"api/organizations/{organization}/outcomes/{Guid.NewGuid()}",
            new { projectId = other, statement = "Faster search" });

        Assert.Equal(HttpStatusCode.NotFound, project.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outcome.StatusCode);
    }

    [Fact]
    public async Task Another_team_can_take_over_a_project()
    {
        var organization = await CreateOrganizationAsync();
        var team = Guid.NewGuid();
        await PutAsync($"api/organizations/{organization}/teams/{team}", new { name = "Platform" });

        var changed = await PutAsync(
            $"api/organizations/{organization}/projects/{organization}/details", new { name = "Billing", teamId = team });

        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        var project = Assert.Single(await ListAsync<ProjectView>(organization, "projects"));
        Assert.Equal(("Billing", team), (project.Name, project.TeamId));
    }

    [Fact]
    public async Task What_belongs_to_another_organization_cannot_be_changed()
    {
        var organization = await CreateOrganizationAsync();
        var other = await CreateOrganizationAsync();
        var repository = Guid.NewGuid();
        await PutAsync(
            $"api/organizations/{other}/repositories/{repository}",
            new { projectId = other, url = "https://github.com/harbor/billing" });
        var root = $"api/organizations/{organization}";

        HttpResponseMessage[] answers =
        [
            await PutAsync($"{root}/teams/{other}/name", new { name = "Mine" }),
            await PutAsync($"{root}/projects/{other}/details", new { name = "Mine", teamId = organization }),
            await PutAsync($"{root}/projects/{organization}/details", new { name = "Mine", teamId = other }),
            await PutAsync($"{root}/repositories/{repository}/url", new { url = "https://github.com/mine/billing" }),
        ];

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode));
    }

    private async Task<Guid> CreateOrganizationAsync()
    {
        var id = Guid.NewGuid();
        (await PutAsync($"api/organizations/{id}", new { name = "Harbor" })).EnsureSuccessStatusCode();
        return id;
    }

    private Task<HttpResponseMessage> AddProjectAsync(Guid organization, Guid id, string name, Guid teamId) =>
        PutAsync($"api/organizations/{organization}/projects/{id}", new { name, teamId });

    private Task<HttpResponseMessage> PutAsync(string path, object body) => client.PutAsJsonAsync(path, body);

    private async Task<List<T>> ListAsync<T>(Guid organization, string kind) =>
        (await client.GetFromJsonAsync<List<T>>($"api/organizations/{organization}/{kind}"))!;

    private sealed record TeamView(Guid Id, string Name);

    private sealed record ProjectView(Guid Id, string Name, Guid TeamId);
}
