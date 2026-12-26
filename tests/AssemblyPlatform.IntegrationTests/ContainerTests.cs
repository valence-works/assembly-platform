using System.Diagnostics;
using System.Reflection;
using AssemblyPlatform.Agents;
using AssemblyPlatform.Data;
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

    /// <summary>The builder ignores that its input closes, so it outlives Assembly.</summary>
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

        await server.KillAndRestartAsync();

        var second = await WaitForContainersAsync(workspace, containers => containers != "" && containers.Trim() != first);
        Assert.DoesNotContain(first, second, StringComparison.Ordinal);

        await team.PauseAsync(isPaused: true);

        await WaitForContainersAsync(workspace, containers => containers == "");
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
