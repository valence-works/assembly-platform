using System.Diagnostics;
using System.Reflection;
using AssemblyPlatform.Agents;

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
        var look = $"env; cat /proc/*/environ '{secrets}' ../secrets.json; ls -a / /var/run; grep CapEff /proc/self/status; touch made; true";
        var program = new AgentProgram
        {
            Name = "curious",
            Image = Image,
            Command = "sh",
            Arguments = ["-c", look],
            Environment = ["ASSEMBLY_TEST_KEY"],
        };

        var seen = await RunAsync(AgentCommand.Write(program, workspace, Guid.NewGuid()));

        Assert.Contains("key-of-the-vendor", seen, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", seen.Replace("secrets.json", "", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain("docker.sock", seen, StringComparison.Ordinal);
        Assert.Contains("CapEff:\t0000000000000000", seen, StringComparison.Ordinal);
        // Fails when the file belongs to somebody else than whoever runs Assembly.
        await File.AppendAllTextAsync(Path.Combine(workspace, "made"), "mine", TestContext.Current.CancellationToken);
        folder.Delete(recursive: true);
    }

    [Fact]
    public async Task A_container_ends_with_its_session()
    {
        await BuildImageAsync();
        var program = new AgentProgram { Name = "deaf", Image = Image, Command = "sleep", Arguments = ["600"] };
        var sessionId = Guid.NewGuid();
        using var process = Process.Start(AgentCommand.Write(program, Path.GetTempPath(), sessionId))!;
        while (await ListAsync(sessionId) == "")
        {
            Assert.False(process.HasExited, "The container did not start.");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        process.Kill();
        Assert.NotEqual("", await ListAsync(sessionId));

        await (await AgentContainer.ClaimAsync(sessionId)).DisposeAsync();

        Assert.Equal("", await ListAsync(sessionId));
    }

    private static Task<string> ListAsync(Guid sessionId) =>
        RunAsync(new("docker", ["ps", "--quiet", "--filter", $"name=assembly-{sessionId}"]));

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
