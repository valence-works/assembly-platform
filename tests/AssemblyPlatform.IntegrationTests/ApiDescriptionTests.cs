using System.Text.Json;
using AssemblyPlatform.Host;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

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
            if (operation.Value.TryGetProperty("requestBody", out var body))
            {
                Assert.NotEqual("get", operation.Name);
                var schema = body.GetProperty("content").GetProperty("application/json").GetProperty("schema");
                Assert.EndsWith("Request", schema.GetProperty("$ref").GetString(), StringComparison.Ordinal);
            }
        });
    }

    /// <summary>
    /// Builds it outside the modules, as the command does that feeds the front end. A request over HTTP runs
    /// inside them, where a service is recognized and the mistake stays hidden.
    /// </summary>
    private async Task<JsonElement> ReadAsync()
    {
        await platform.Services.GetRequiredService<PlatformShell>().ActivateAsync(default);
        var document = await platform.Services
            .GetRequiredKeyedService<IOpenApiDocumentProvider>("v1")
            .GetOpenApiDocumentAsync();
        return JsonDocument.Parse(await document.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_1)).RootElement;
    }
}
