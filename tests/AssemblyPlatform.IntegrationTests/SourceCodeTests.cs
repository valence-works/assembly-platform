using AssemblyPlatform.Agents;
using AssemblyPlatform.Organizations.Contracts;
using Microsoft.Extensions.Options;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>Assembly's own copy of the code decides what can be submitted, not what an agent says.</summary>
public sealed class SourceCodeTests : IAsyncLifetime
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("assembly-tests-");
    private readonly SourceCode sourceCode;
    private ProjectRepository repository = new(Guid.NewGuid(), "");

    public SourceCodeTests() =>
        sourceCode = new(Options.Create(new AgentSettings { WorkspaceFolder = Path.Combine(folder.FullName, "work") }));

    private string Origin => Path.Combine(folder.FullName, "origin");

    public async ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(Origin);
        await TestGit.RunAsync(Origin, "init", "--quiet", "--initial-branch=main");
        await CommitAsync(Origin, "first");
        repository = repository with { Url = new Uri(Origin).AbsoluteUri };
    }

    public ValueTask DisposeAsync()
    {
        folder.Delete(recursive: true);
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task A_kept_version_survives_its_workspace()
    {
        var builder = await CopyAsync("builder");
        var version = await CommitAsync(builder, "work");
        Assert.Null(await KeepAsync(builder, version));
        Directory.Delete(builder, recursive: true);

        var reviewer = await CopyAsync("reviewer", version);

        Assert.Equal(version, await TestGit.RunAsync(reviewer, "rev-parse", "HEAD"));
        Assert.True(File.Exists(Path.Combine(reviewer, "work")));
    }

    [Fact]
    public async Task A_workspace_starts_from_the_newest_code_and_does_not_know_where_it_came_from()
    {
        await CopyAsync("earlier");
        var newest = await CommitAsync(Origin, "second");

        var workspace = await CopyAsync("later");

        Assert.Equal(newest, await TestGit.RunAsync(workspace, "rev-parse", "HEAD"));
        Assert.Equal("", await TestGit.RunAsync(workspace, "remote"));
    }

    [Fact]
    public async Task A_branch_can_make_way_for_a_folder_of_the_same_name()
    {
        await TestGit.RunAsync(Origin, "branch", "feature");
        await CopyAsync("earlier");
        await TestGit.RunAsync(Origin, "branch", "--move", "feature", "feature/export");

        await CopyAsync("later");
    }

    [Fact]
    public async Task The_default_branch_can_get_another_name()
    {
        await CopyAsync("earlier");
        await TestGit.RunAsync(Origin, "branch", "--move", "main", "trunk");

        var workspace = await CopyAsync("later");

        Assert.True(File.Exists(Path.Combine(workspace, "first")));
        await TestGit.RunAsync(workspace, "checkout", "--quiet", "--orphan", "unrelated");
        Assert.NotNull(await KeepAsync(workspace, await CommitAsync(workspace, "unrelated")));
    }

    [Fact]
    public async Task A_version_has_to_exist_and_to_build_on_what_was_approved()
    {
        var first = await CopyAsync("first");
        var approved = await CommitAsync(first, "approved");
        Assert.Null(await KeepAsync(first, approved));
        var second = await CopyAsync("second");
        var besideIt = await CommitAsync(second, "beside");

        Assert.Equal(
            "That commit is not in your workspace. Commit your work first.", await KeepAsync(second, new('a', 40)));
        Assert.Equal("Name the commit by its full hash of 40 lowercase characters.", await KeepAsync(second, "HEAD"));
        Assert.Equal(
            "That commit does not build on the version you started from.", await KeepAsync(second, besideIt, approved));
        Assert.Null(await KeepAsync(second, besideIt));
    }

    [Fact]
    public async Task Work_that_shares_no_history_is_refused()
    {
        var workspace = await CopyAsync("workspace");
        await TestGit.RunAsync(workspace, "checkout", "--quiet", "--orphan", "unrelated");
        var unrelated = await CommitAsync(workspace, "unrelated");

        Assert.Equal(
            "That commit does not build on the version you started from.", await KeepAsync(workspace, unrelated));
    }

    private async Task<string> CopyAsync(string name, string? commit = null)
    {
        var workspace = Path.Combine(folder.FullName, name);
        await sourceCode.CopyToAsync(repository, commit, workspace, default);
        return workspace;
    }

    private Task<string?> KeepAsync(string workspace, string commit, string? startCommit = null) =>
        sourceCode.KeepAsync(repository.Id, workspace, commit, startCommit, default);

    private static async Task<string> CommitAsync(string path, string file)
    {
        await File.WriteAllTextAsync(Path.Combine(path, file), file);
        await TestGit.RunAsync(path, "add", ".");
        await TestGit.RunAsync(
            path, "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "commit", "--quiet", "-m", file);
        return await TestGit.RunAsync(path, "rev-parse", "HEAD");
    }
}
