using System.Diagnostics.CodeAnalysis;

namespace AssemblyPlatform.Repositories;

/// <summary>A repository on GitHub, by the name GitHub knows it by.</summary>
internal sealed record GitHubRepository(string Owner, string Name)
{
    public const string Host = "https://github.com/";

    /// <summary>Returns false when the address is not on GitHub.</summary>
    public static bool TryParse(string url, [NotNullWhen(true)] out GitHubRepository? repository)
    {
        repository = null;
        if (!url.StartsWith(Host, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var parts = url[Host.Length..].Trim('/').Split('/');
        if (parts.Length == 2)
        {
            var name = parts[1];
            repository = new(
                parts[0], name.EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name);
        }

        return repository is not null;
    }

    /// <summary>Whether this is the address of one of its pull requests.</summary>
    public bool HasPullRequest(string url) =>
        url.StartsWith($"{Host}{this}/pull/", StringComparison.OrdinalIgnoreCase);

    public override string ToString() => $"{Owner}/{Name}";
}
