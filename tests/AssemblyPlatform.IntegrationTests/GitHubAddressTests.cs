using System.Text;
using AssemblyPlatform.Repositories;
using Microsoft.Extensions.Options;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>The token goes to GitHub and nowhere else.</summary>
public sealed class GitHubAddressTests
{
    [Theory]
    [InlineData("https://github.com/harbor/shop", "harbor/shop")]
    [InlineData("https://github.com/harbor/shop.git", "harbor/shop")]
    [InlineData("https://github.com/harbor/shop/", "harbor/shop")]
    [InlineData("https://github.com/harbor", null)]
    [InlineData("https://github.com.example/harbor/shop", null)]
    [InlineData("https://git.example/harbor/shop", null)]
    [InlineData("file:///harbor/shop", null)]
    public void Only_an_address_on_GitHub_gets_the_token(string url, string? name)
    {
        using var gitHub = new GitHub(Options.Create(new GitHubSettings { Token = "secret" }));

        var access = gitHub.AllowGit(url);

        Assert.Equal(name, GitHubRepository.TryParse(url, out var repository) ? repository.ToString() : null);
        Assert.Equal(name is null, access.Count == 0);
        if (name is not null)
        {
            Assert.Equal("http.https://github.com/.extraheader", access["GIT_CONFIG_KEY_0"]);
            Assert.EndsWith(
                Convert.ToBase64String(Encoding.ASCII.GetBytes("x-access-token:secret")),
                access["GIT_CONFIG_VALUE_0"],
                StringComparison.Ordinal);
        }
    }
}
