using System.Diagnostics;

namespace AssemblyPlatform.IntegrationTests;

internal static class TestGit
{
    /// <summary>Makes a new repository with one commit.</summary>
    public static async Task CreateRepositoryAsync(string folder)
    {
        Directory.CreateDirectory(folder);
        await RunAsync(folder, "init", "--quiet", "--initial-branch=main");
        await CommitAsync(folder, "first");
    }

    /// <summary>Commits a new file and returns the commit.</summary>
    public static async Task<string> CommitAsync(string folder, string file)
    {
        await File.WriteAllTextAsync(Path.Combine(folder, file), file);
        await RunAsync(folder, "add", ".");
        await RunAsync(
            folder, "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "commit", "--quiet", "-m", file);
        return await RunAsync(folder, "rev-parse", "HEAD");
    }

    public static async Task<string> RunAsync(string folder, params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo("git", ["-C", folder, .. arguments])
        {
            RedirectStandardOutput = true,
        })!;
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        Assert.Equal(0, process.ExitCode);
        return output.Trim();
    }
}
