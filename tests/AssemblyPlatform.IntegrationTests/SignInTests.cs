using System.Net;
using System.Net.Http.Json;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>Only the founder decides, whatever else can reach the port.</summary>
public sealed class SignInTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    [Theory]
    [InlineData("GET", "api/organizations")]
    [InlineData("PUT", "api/organizations/5f0c0d0e-7a0b-4a53-9d0a-0d8b1c1f2a3b")]
    [InlineData("GET", "api/agent-programs")]
    [InlineData("GET", "openapi/v1.json")]
    public async Task Nothing_answers_a_stranger(string method, string path)
    {
        using var stranger = platform.CreateStranger();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        request.Content = method == "PUT" ? JsonContent.Create(new { name = "Harbor" }) : null;

        var response = await stranger.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("wrong", HttpStatusCode.Unauthorized)]
    [InlineData("", HttpStatusCode.Unauthorized)]
    [InlineData(PlatformFixture.SignInKey, HttpStatusCode.OK)]
    public async Task The_key_lets_the_founder_in(string key, HttpStatusCode expected)
    {
        using var client = platform.CreateStranger();

        var answer = await client.GetAsync($"sign-in?key={key}");

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Equal(expected, (await client.GetAsync("api/organizations")).StatusCode);
    }

    [Fact]
    public async Task Another_site_cannot_use_the_cookie()
    {
        using var client = platform.CreateStranger();

        var answer = await client.GetAsync($"sign-in?key={PlatformFixture.SignInKey}");

        var cookie = Assert.Single(answer.Headers.GetValues("Set-Cookie"));
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
    }
}
