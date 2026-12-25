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
    public async Task Every_request_body_is_a_request_type()
    {
        var operations = (await ReadAsync()).GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject());

        Assert.All(operations, operation =>
        {
            var takesBody = operation.Name is "put" or "post" or "patch";
            Assert.Equal(takesBody, operation.Value.TryGetProperty("requestBody", out var body));
            if (takesBody)
            {
                var schema = body.GetProperty("content").GetProperty("application/json").GetProperty("schema");
                Assert.EndsWith("Request", schema.GetProperty("$ref").GetString(), StringComparison.Ordinal);
            }
        });
    }

    private async Task<JsonElement> ReadAsync()
    {
        var json = await platform.CreateClient().GetStringAsync("openapi/v1.json");
        return JsonDocument.Parse(json).RootElement;
    }
}
