using AssemblyPlatform.Organizations.Contracts;
using AssemblyPlatform.Repositories.Contracts;
using Microsoft.AspNetCore.Hosting;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>The whole application, with repositories that it believes are on GitHub.</summary>
public sealed class GitHubFixture : PlatformFixture
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("assembly-tests-");
    private Uri? apiUrl;

    public GitHubFixture()
    {
        GitHub = new FakeGitHub(folder.FullName);

        // Git itself takes the address for this folder, so that nothing leaves this machine.
        var configuration = Path.Combine(folder.FullName, "gitconfig");
        File.WriteAllText(
            configuration,
            $"[url \"{new Uri(folder.FullName).AbsoluteUri}/\"]\n  insteadOf = https://github.com/harbor/\n");
        Environment.SetEnvironmentVariable("GIT_CONFIG_GLOBAL", configuration);
    }

    internal FakeGitHub GitHub { get; }

    /// <summary>Makes a new repository with one commit, and returns its address.</summary>
    public async Task<string> CreateRepositoryAsync()
    {
        var name = Guid.NewGuid().ToString("N");
        await TestGit.CreateRepositoryAsync(Path.Combine(folder.FullName, name));
        return $"https://github.com/harbor/{name}";
    }

    /// <summary>The folder behind an address.</summary>
    public string PathOf(string url) => Path.Combine(folder.FullName, Path.GetFileName(url));

    /// <summary>Does what an agent does up to submitting: commits in a workspace. Returns the commit.</summary>
    internal async Task<string> BuildAsync(ISourceCode sourceCode, ProjectRepository repository, string? start = null)
    {
        var workspace = Path.Combine(folder.FullName, Guid.NewGuid().ToString("N"));
        await sourceCode.CopyToAsync(repository, start, workspace, default);
        var commit = await TestGit.CommitAsync(workspace, Guid.NewGuid().ToString("N"));
        Assert.Null(await sourceCode.KeepAsync(repository.Id, workspace, commit, start, default));
        return commit;
    }

    public override async ValueTask InitializeAsync()
    {
        apiUrl = await GitHub.StartAsync();
        await base.InitializeAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        Environment.SetEnvironmentVariable("GIT_CONFIG_GLOBAL", null);
        await base.DisposeAsync();
        await GitHub.DisposeAsync();
        folder.Delete(recursive: true);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Repositories:Folder", Path.Combine(folder.FullName, "copies"));
        builder.UseSetting("Repositories:CheckInterval", "00:00:00");
        builder.UseSetting("GitHub:Token", FakeGitHub.Token);
        builder.UseSetting("GitHub:ApiUrl", apiUrl!.AbsoluteUri);
    }
}
