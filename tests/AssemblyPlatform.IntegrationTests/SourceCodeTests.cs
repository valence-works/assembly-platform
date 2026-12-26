using AssemblyPlatform.Repositories;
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
        sourceCode = new(
            Options.Create(new RepositorySettings { Folder = Path.Combine(folder.FullName, "copies") }),
            new GitHub(Options.Create(new GitHubSettings())));

    private string Origin => Path.Combine(folder.FullName, "origin");

    public async ValueTask InitializeAsync()
    {
        await TestGit.CreateRepositoryAsync(Origin);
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
        var version = await TestGit.CommitAsync(builder, "work");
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
        var newest = await TestGit.CommitAsync(Origin, "second");

        var workspace = await CopyAsync("later");

        Assert.Equal(newest, await TestGit.RunAsync(workspace, "rev-parse", "HEAD"));
        Assert.Equal("", await TestGit.RunAsync(workspace, "remote"));
    }

    [Fact]
    public async Task A_repository_can_move()
    {
        await CopyAsync("earlier");
        Directory.Move(Origin, $"{Origin}-moved");
        repository = repository with { Url = new Uri($"{Origin}-moved").AbsoluteUri };
        var newest = await TestGit.CommitAsync($"{Origin}-moved", "second");

        var workspace = await CopyAsync("later");

        Assert.Equal(newest, await TestGit.RunAsync(workspace, "rev-parse", "HEAD"));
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
        Assert.NotNull(await KeepAsync(workspace, await TestGit.CommitAsync(workspace, "unrelated")));
    }

    [Fact]
    public async Task A_version_has_to_exist_and_to_build_on_what_was_approved()
    {
        var first = await CopyAsync("first");
        var approved = await TestGit.CommitAsync(first, "approved");
        Assert.Null(await KeepAsync(first, approved));
        var second = await CopyAsync("second");
        var besideIt = await TestGit.CommitAsync(second, "beside");

        Assert.Equal(
            "That commit is not in your workspace. Commit your work first.", await KeepAsync(second, new('a', 40)));
        Assert.Equal("Name the commit by its full hash of 40 lowercase characters.", await KeepAsync(second, "HEAD"));
        Assert.Equal(
            "That commit does not build on the version you started from.", await KeepAsync(second, besideIt, approved));
        Assert.Null(await KeepAsync(second, besideIt));
    }

    [Fact]
    public async Task An_empty_repository_is_refused()
    {
        var empty = Path.Combine(folder.FullName, "empty");
        Directory.CreateDirectory(empty);
        await TestGit.RunAsync(empty, "init", "--quiet");
        repository = new(Guid.NewGuid(), new Uri(empty).AbsoluteUri);

        var refusal = await Assert.ThrowsAsync<RepositoryException>(() => CopyAsync("workspace"));

        Assert.Equal("This repository is empty. Add a first commit to it.", refusal.Message);
    }

    [Fact]
    public async Task A_result_never_replaces_what_somebody_else_pushed()
    {
        var workspace = await CopyAsync("workspace");
        var result = await TestGit.CommitAsync(workspace, "result");
        await KeepAsync(workspace, result);
        await TestGit.RunAsync(Origin, "checkout", "--quiet", "-b", "shared");
        var elsewhere = await TestGit.CommitAsync(Origin, "elsewhere");
        await TestGit.RunAsync(Origin, "checkout", "--quiet", "main");

        await Assert.ThrowsAsync<RepositoryException>(() =>
            sourceCode.PushAsync(repository, result, "shared", default));

        Assert.Equal(elsewhere, await TestGit.RunAsync(Origin, "rev-parse", "shared"));
    }

    [Fact]
    public async Task Work_that_shares_no_history_is_refused()
    {
        var workspace = await CopyAsync("workspace");
        await TestGit.RunAsync(workspace, "checkout", "--quiet", "--orphan", "unrelated");
        var unrelated = await TestGit.CommitAsync(workspace, "unrelated");

        Assert.Equal(
            "That commit does not build on the version you started from.", await KeepAsync(workspace, unrelated));
    }

    private async Task<string> CopyAsync(string name, string? commit = null)
    {
        var workspace = Path.Combine(folder.FullName, name);
        await sourceCode.CopyToAsync(repository, commit, workspace, default);
        return workspace;
    }

    [Fact]
    public async Task Git_that_complains_without_end_does_not_fill_the_memory()
    {
        string[] complain = ["-c", "alias.complain=!yes | head -c 1000000 >&2", "complain"];

        var result = await Git.TryRunAsync(Origin, complain, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal(100_000, result.Error.Length);
    }

    private Task<string?> KeepAsync(string workspace, string commit, string? startCommit = null) =>
        sourceCode.KeepAsync(repository.Id, new(workspace), commit, startCommit, default);
}
