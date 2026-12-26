using System.Diagnostics;
using System.Reflection;
using AssemblyPlatform.Agents;
using AssemblyPlatform.Data;
using AssemblyPlatform.Organizations.Contracts;
using AssemblyPlatform.Repositories;
using AssemblyPlatform.Repositories.Contracts;
using Microsoft.Extensions.Options;
using Npgsql;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>Agents in real containers. Without Docker these are skipped, except where every check has to run.</summary>
public sealed class ContainerTests
{
    private const string Image = "assembly-simulated-agent";

    [Fact]
    public async Task An_agent_in_a_container_does_all_its_work()
    {
        await BuildImageAsync();
        await using var server = await ServerProcess.StartContainedAsync(Image, ("contained", []));
        var team = await TestTeam.CreateRunningAsync(
            server.Founder, await server.CreateRepositoryAsync(), new { startOfWork = "RightAway" }, "contained", "contained");

        await team.WaitForOutcomeAsync(outcome => outcome.State == "Ready");

        // The last one may still be on its way out.
        Assert.DoesNotContain(await team.ListSessionsAsync(), session => session.State == "Failed");
    }

    /// <summary>Git on this machine would not find the commit.</summary>
    [Fact]
    public async Task Submitted_code_comes_from_inside_the_container()
    {
        await BuildImageAsync();
        await using var server = await ServerProcess.StartContainedAsync(Image, ("hidden", ["--hide-history"]));
        var team = await TestTeam.CreateRunningAsync(
            server.Founder, await server.CreateRepositoryAsync(), new { startOfWork = "RightAway" }, "hidden", "hidden");

        // Nobody reviews what was not submitted.
        await team.WaitForSessionAsync("Review", seconds: 60);
    }

    [Fact]
    public async Task An_agent_in_a_container_finds_nothing_of_Assembly()
    {
        await BuildImageAsync();
        var folder = Directory.CreateTempSubdirectory("assembly-container-");
        var workspace = folder.CreateSubdirectory("workspace").FullName;
        var secrets = Path.Combine(folder.FullName, "secrets.json");
        await File.WriteAllTextAsync(secrets, "secret-in-a-file", TestContext.Current.CancellationToken);
        Environment.SetEnvironmentVariable("ASSEMBLY_TEST_SECRET", "secret-of-assembly");
        Environment.SetEnvironmentVariable("ASSEMBLY_TEST_KEY", "key-of-the-vendor");
        var look = $"env; cat /proc/*/environ '{secrets}' ../secrets.json; ls -a / /var/run; grep -E 'CapEff|NoNewPrivs' /proc/self/status; touch made; true";
        var program = new AgentProgram
        {
            Name = "curious",
            Image = Image,
            Command = "sh",
            Arguments = ["-c", look],
            Environment = ["ASSEMBLY_TEST_KEY"],
        };

        var seen = await RunAsync(AgentCommand.Write(program, workspace));

        Assert.Contains("key-of-the-vendor", seen, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", seen.Replace("secrets.json", "", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain("docker.sock", seen, StringComparison.Ordinal);
        Assert.Contains("CapEff:\t0000000000000000", seen, StringComparison.Ordinal);
        Assert.Contains("NoNewPrivs:\t1", seen, StringComparison.Ordinal);
        // Fails when the file belongs to somebody else than whoever runs Assembly.
        await File.AppendAllTextAsync(Path.Combine(workspace, "made"), "mine", TestContext.Current.CancellationToken);
        folder.Delete(recursive: true);
    }

    /// <summary>
    /// The builder ignores that its input closes, so it outlives Assembly. So does an agent whose session ended while
    /// Assembly was down, and nobody comes back to its workspace.
    /// </summary>
    [Fact]
    public async Task Only_one_agent_is_ever_at_work_in_a_workspace()
    {
        await BuildImageAsync();
        await using var server = await ServerProcess.StartContainedAsync(
            Image, ("good", []), ("deaf", ["--stall", "--linger"]));
        var team = await TestTeam.CreateRunningAsync(
            server.Founder, await server.CreateRepositoryAsync(), new { startOfWork = "RightAway" }, "deaf", "deaf");
        var building = await team.WaitForSessionAsync("Build", seconds: 60);
        var workspace = Path.Combine(server.Workspaces, "tasks", $"{building.TaskId}");
        var first = await WaitForContainersAsync(workspace, containers => containers != "");
        var left = Path.Combine(server.Workspaces, "sessions", "left");
        await using var leftover = await StartSleepingAsync(left);

        await server.KillAndRestartAsync();

        var second = await WaitForContainersAsync(workspace, containers => containers != "" && containers.Trim() != first);
        Assert.DoesNotContain(first, second, StringComparison.Ordinal);
        await WaitForContainersAsync(left, containers => containers == "");

        await team.PauseAsync(isPaused: true);

        await WaitForContainersAsync(workspace, containers => containers == "");
    }

    [Fact]
    public void The_workspace_folder_may_be_configured_as_a_relative_path()
    {
        var settings = new AgentSettings { WorkspaceFolder = Path.Combine("elsewhere", "..", "workspaces") };

        Assert.Equal(Path.Combine(Environment.CurrentDirectory, "workspaces"), settings.WorkspaceFolder);
    }

    /// <summary>An agent can make its workspace point at any folder, such as another repository of the founder.</summary>
    [Fact]
    public async Task A_link_out_of_the_workspace_leads_nowhere()
    {
        await BuildImageAsync();
        var folder = Directory.CreateTempSubdirectory("assembly-container-").FullName;
        var origin = Path.Combine(folder, "origin");
        var secret = Path.Combine(folder, "secret");
        var workspace = Path.Combine(folder, "workspace");
        await TestGit.CreateRepositoryAsync(origin);
        var repository = new ProjectRepository(Guid.NewGuid(), new Uri(origin).AbsoluteUri);
        using var gitHub = new GitHub(Options.Create(new GitHubSettings()));
        var sourceCode = new SourceCode(
            Options.Create(new RepositorySettings { Folder = Path.Combine(folder, "copies") }), gitHub);
        // Has the same beginning, so Assembly has no other reason to refuse it.
        await sourceCode.CopyToAsync(repository, null, secret, TestContext.Current.CancellationToken);
        var commit = await TestGit.CommitAsync(secret, "secret");
        await sourceCode.CopyToAsync(repository, null, workspace, TestContext.Current.CancellationToken);
        var older = await TestGit.CommitAsync(workspace, "older");
        await TestGit.CommitAsync(workspace, "newer");
        await using var container = await StartSleepingAsync(workspace);
        Assert.Null(await KeepAsync(AgentContainer.FindCode(workspace), older));

        Directory.Delete(Path.Combine(workspace, ".git"), recursive: true);
        await File.WriteAllTextAsync(
            Path.Combine(workspace, ".git"), $"gitdir: {secret}/.git", TestContext.Current.CancellationToken);

        Assert.Equal(
            "That commit is not in your workspace. Commit your work first.",
            await KeepAsync(AgentContainer.FindCode(workspace), commit));
        // Git on this machine follows the link and copies what it finds.
        Assert.Null(await KeepAsync(new(workspace), commit));
        Directory.Delete(folder, recursive: true);

        Task<string?> KeepAsync(CodeLocation code, string version) =>
            sourceCode.KeepAsync(repository.Id, code, version, null, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Cleaning_up_leaves_the_agents_of_another_Assembly_alone()
    {
        await BuildImageAsync();
        var folder = Directory.CreateTempSubdirectory("assembly-container-");
        var left = Path.Combine(folder.FullName, "workspaces", "left");
        var elsewhere = Path.Combine(folder.FullName, "workspaces-elsewhere", "busy");
        await using var ours = await StartSleepingAsync(left);
        await using var theirs = await StartSleepingAsync(elsewhere);

        await AgentContainer.RemoveLeftoversAsync(Path.Combine(folder.FullName, "workspaces"));

        await WaitForContainersAsync(left, containers => containers == "");
        Assert.NotEqual("", await WaitForContainersAsync(elsewhere, _ => true));
        folder.Delete(recursive: true);
    }

    [Theory]
    [InlineData("assembly", false)]
    [InlineData("something else", true)]
    public async Task A_password_that_everybody_knows_does_not_count(string password, bool isNeeded)
    {
        await using var database = new TestDatabase();
        await database.CreateAsync();
        var role = $"assembly_test_{Guid.NewGuid():N}";
        await using var owner = NpgsqlDataSource.Create(database.ConnectionString);
        await RunSqlAsync(owner, $"CREATE ROLE {role} LOGIN PASSWORD '{password}'");
        try
        {
            await using var source = NpgsqlDataSource.Create(
                new NpgsqlConnectionStringBuilder(database.ConnectionString) { Username = role, Password = password });

            Assert.Equal(
                isNeeded, await new DatabasePassword(source).IsNeededAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            await RunSqlAsync(owner, $"DROP ROLE {role}");
        }
    }

    private static async Task<AgentContainer> StartSleepingAsync(string workspace)
    {
        Directory.CreateDirectory(workspace);
        var program = new AgentProgram { Name = "asleep", Image = Image, Command = "sleep", Arguments = ["600"] };
        using var _ = Process.Start(AgentCommand.Write(program, workspace));
        await WaitForContainersAsync(workspace, containers => containers != "");
        return new AgentContainer(workspace);
    }

    private static async Task RunSqlAsync(NpgsqlDataSource database, string sql)
    {
        await using var command = database.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<string> WaitForContainersAsync(string workspace, Predicate<string> isReached)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(60);
        while (true)
        {
            var containers = await RunAsync(new("docker", ["ps", "--quiet", "--filter", $"volume={workspace}"]));
            if (isReached(containers))
            {
                return containers.Trim();
            }

            Assert.True(DateTime.UtcNow < deadline, $"Containers at work: {containers}");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }

    private static async Task BuildImageAsync()
    {
        var hasToRun = Environment.GetEnvironmentVariable("CI") is not null;
        Assert.SkipUnless(hasToRun || await HasDockerAsync(), "Docker does not run here.");
        var folder = typeof(ContainerTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(metadata => metadata.Key == "SimulatedAgentFolder").Value!;
        using var build = Process.Start("docker", ["build", "--quiet", "--tag", Image, folder]);
        await build.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, build.ExitCode);
    }

    private static async Task<bool> HasDockerAsync()
    {
        try
        {
            using var info = Process.Start(new ProcessStartInfo("docker", ["info"]) { RedirectStandardOutput = true })!;
            await info.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            await info.WaitForExitAsync(TestContext.Current.CancellationToken);
            return info.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    /// <summary>Returns everything it printed.</summary>
    private static async Task<string> RunAsync(ProcessStartInfo start)
    {
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        return await output + await error;
    }
}
