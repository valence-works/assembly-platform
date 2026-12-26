using System.Net;
using System.Net.Http.Json;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>Defining the roles of an organization and the agents that fill them.</summary>
public sealed class TeamTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    private const string RoleInstructions = "Build what the task asks for.";

    private readonly HttpClient client = platform.CreateFounder();

    [Fact]
    public async Task Several_agents_can_fill_a_role_the_founder_defined()
    {
        var organization = await CreateOrganizationAsync();
        var role = await AddRoleAsync(organization);

        await AddAgentAsync(organization, Guid.NewGuid(), "Ada", role);
        await AddAgentAsync(organization, Guid.NewGuid(), "Grace", role);

        var storedRole = Assert.Single(await ListAsync<RoleView>(organization, "roles"));
        Assert.Equal(new RoleView(role, "Builder", RoleInstructions, organization), storedRole);
        var agents = await ListAsync<AgentView>(organization, "agents");
        Assert.Equal([("Ada", role), ("Grace", role)], agents.Select(agent => (agent.Name, agent.RoleId)));
    }

    [Fact]
    public async Task Repeating_a_request_adds_one_role_and_one_agent()
    {
        var organization = await CreateOrganizationAsync();
        var role = Guid.NewGuid();
        var agent = Guid.NewGuid();

        foreach (var _ in Enumerable.Range(0, 2))
        {
            Assert.Equal(HttpStatusCode.OK, (await PutRoleAsync(organization, role, "Builder", RoleInstructions)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await AddAgentAsync(organization, agent, "Ada", role)).StatusCode);
        }

        Assert.Single(await ListAsync<RoleView>(organization, "roles"));
        Assert.Single(await ListAsync<AgentView>(organization, "agents"));
    }

    [Fact]
    public async Task Reusing_an_id_with_other_details_is_refused()
    {
        var organization = await CreateOrganizationAsync();
        var builder = await AddRoleAsync(organization);
        var reviewer = await AddRoleAsync(organization);
        var agent = Guid.NewGuid();
        await AddAgentAsync(organization, agent, "Ada", builder);

        var changedRole = await PutRoleAsync(organization, builder, "Builder", "Do something else.");
        var changedAgent = await AddAgentAsync(organization, agent, "Ada", reviewer);

        Assert.Equal(HttpStatusCode.Conflict, changedRole.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, changedAgent.StatusCode);
    }

    [Fact]
    public async Task An_agent_cannot_fill_a_role_of_another_organization()
    {
        var role = await AddRoleAsync(await CreateOrganizationAsync());
        var otherOrganization = await CreateOrganizationAsync();

        var response = await AddAgentAsync(otherOrganization, Guid.NewGuid(), "Ada", role);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await ListAsync<AgentView>(otherOrganization, "agents"));
    }

    [Fact]
    public async Task An_unknown_organization_cannot_have_roles()
    {
        var response = await PutRoleAsync(Guid.NewGuid(), Guid.NewGuid(), "Builder", RoleInstructions);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(" ", RoleInstructions)]
    [InlineData("Builder", " ")]
    public async Task A_role_needs_a_name_and_instructions(string name, string instructions)
    {
        var organization = await CreateOrganizationAsync();

        var response = await PutRoleAsync(organization, Guid.NewGuid(), name, instructions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_role_can_be_described_better()
    {
        var organization = await CreateOrganizationAsync();
        var role = await AddRoleAsync(organization);
        var details = new { name = "Writer", instructions = "Write short sentences." };

        var changed = await ChangeRoleAsync(organization, role, details);
        var fromElsewhere = await ChangeRoleAsync(await CreateOrganizationAsync(), role, details);

        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, fromElsewhere.StatusCode);
        var view = Assert.Single(await ListAsync<RoleView>(organization, "roles"));
        Assert.Equal((details.name, details.instructions), (view.Name, view.Instructions));
    }

    private Task<HttpResponseMessage> ChangeRoleAsync(Guid organization, Guid role, object details) =>
        client.PutAsJsonAsync($"api/organizations/{organization}/roles/{role}/details", details);

    private async Task<Guid> CreateOrganizationAsync()
    {
        var id = Guid.NewGuid();
        var response = await client.PutAsJsonAsync($"api/organizations/{id}", new { name = "Harbor" });
        response.EnsureSuccessStatusCode();
        return id;
    }

    private async Task<Guid> AddRoleAsync(Guid organization)
    {
        var id = Guid.NewGuid();
        (await PutRoleAsync(organization, id, "Builder", RoleInstructions)).EnsureSuccessStatusCode();
        return id;
    }

    private Task<HttpResponseMessage> PutRoleAsync(Guid organization, Guid id, string name, string instructions) =>
        client.PutAsJsonAsync($"api/organizations/{organization}/roles/{id}", new { name, instructions, teamId = organization });

    private Task<HttpResponseMessage> AddAgentAsync(Guid organization, Guid id, string name, Guid roleId) =>
        client.PutAsJsonAsync($"api/organizations/{organization}/agents/{id}", new { name, roleId });

    private async Task<List<T>> ListAsync<T>(Guid organization, string kind) =>
        (await client.GetFromJsonAsync<List<T>>($"api/organizations/{organization}/{kind}"))!;

    private sealed record RoleView(Guid Id, string Name, string Instructions, Guid TeamId);

    private sealed record AgentView(Guid Id, string Name, Guid RoleId);
}
