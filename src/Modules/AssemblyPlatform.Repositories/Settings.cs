namespace AssemblyPlatform.Repositories;

/// <summary>The "Repositories" section of the configuration.</summary>
internal sealed class RepositorySettings
{
    public const string Section = "Repositories";

    /// <summary>Holds Assembly's own copy of every repository, with every version agents submitted.</summary>
    public string Folder { get; init; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Assembly", "repositories");

    /// <summary>How often to look whether a result can be merged or was merged, and how long to leave
    /// checks to start before merging.</summary>
    public TimeSpan CheckInterval { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>How long after its last change a pull request may wait for its checks before the founder is
    /// asked to look.</summary>
    public TimeSpan CheckPatience { get; init; } = TimeSpan.FromHours(1);
}

/// <summary>The "GitHub" section of the configuration.</summary>
internal sealed class GitHubSettings
{
    public const string Section = "GitHub";

    /// <summary>A secret. Never written to disk, to the database or to a workspace.</summary>
    public string? Token { get; init; }

    public Uri ApiUrl { get; init; } = new("https://api.github.com/");
}
