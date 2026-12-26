namespace AssemblyPlatform.Organizations;

/// <summary>Source code that a project's outcomes may change. Agents only ever get a copy.</summary>
internal sealed class Repository
{
    public const int MaximumUrlLength = 500;

    public required Guid Id { get; init; }
    public required Guid OrganizationId { get; init; }
    public required Guid ProjectId { get; init; }
    public required string Url { get; init; }

    /// <summary>
    /// Only addresses that git reads as plain data. Some of its other forms run a command, and one with a
    /// user name or password in it would end up in logs.
    /// </summary>
    public static bool IsAllowed(string url) =>
        url.Length <= MaximumUrlLength
        && Uri.TryCreate(url, UriKind.Absolute, out var address)
        && address.Scheme is "https" or "file"
        && address.UserInfo.Length == 0
        && address.Query.Length == 0
        && address.Fragment.Length == 0
        && address.AbsolutePath.Length > 1;
}
