using System.Text.Json;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>The front end's client is generated from this description, so it must be complete and clean.</summary>
public sealed class ApiDescriptionTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    [Fact]
    public async Task It_includes_every_module()
    {
        var description = await ReadAsync();

        var paths = description.GetProperty("paths").EnumerateObject().Select(path => path.Name).ToList();
        Assert.Contains("/api/organizations", paths);
        Assert.Contains("/api/organizations/{organizationId}/outcomes", paths);
    }

    /// <summary>Fails when an endpoint takes a module service without [FromServices].</summary>
    [Fact]
    public async Task It_never_mistakes_a_service_for_a_request_body()
    {
        var description = await ReadAsync();

        var schemas = description.GetProperty("components").GetProperty("schemas").EnumerateObject();
        Assert.DoesNotContain(schemas, schema => schema.Name.EndsWith("DbContext", StringComparison.Ordinal));
    }

    private async Task<JsonElement> ReadAsync()
    {
        var json = await platform.CreateClient().GetStringAsync("openapi/v1.json");
        return JsonDocument.Parse(json).RootElement;
    }
}
