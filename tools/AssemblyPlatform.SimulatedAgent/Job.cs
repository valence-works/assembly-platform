using System.Text.RegularExpressions;

namespace AssemblyPlatform.SimulatedAgent;

/// <summary>Finds in the instructions what a script needs to know. A real agent simply reads them.</summary>
internal sealed partial class Job(string instructions)
{
    public string Purpose => PurposePattern().Match(instructions).Groups[1].Value;

    public string Statement => StatementPattern().Match(instructions).Groups[1].Value.Trim();

    /// <summary>The first repository, or nothing when the project has one.</summary>
    public string? RepositoryId =>
        RepositoryPattern().Matches(instructions) is { Count: > 1 } several ? several[0].Groups[1].Value : null;

    /// <summary>Tasks that nobody has, each with the line about who had it before.</summary>
    public IEnumerable<(string TaskId, string HadItBefore)> UnassignedTasks =>
        UnassignedPattern().Matches(instructions).Select(match => (match.Groups[1].Value, match.Groups[2].Value));

    public string CommitToReview => ReviewPattern().Match(instructions).Groups[1].Value;

    /// <summary>The task of a cap that has to be raised, and how far that may go.</summary>
    public (string TaskId, string Limit) Cap =>
        CapPattern().Match(instructions).Groups is var groups ? (groups[1].Value, groups[2].Value) : default;

    public bool HasToAccept => instructions.Contains("Use \"accept_assignment\"", StringComparison.Ordinal);

    public bool HasFindingsToFix => instructions.Contains("Deal with every finding", StringComparison.Ordinal);

    /// <summary>Whether an earlier version of the task to review had a finding.</summary>
    public bool IsLaterVersion =>
        TaskPattern().Split(instructions)
            .First(task => task.Contains($"Version {CommitToReview}", StringComparison.Ordinal))
            .Contains("- Finding:", StringComparison.Ordinal);

    /// <summary>Prefers an agent that did not have the task before.</summary>
    public string FindAgent(string role, string hadItBefore) =>
        AgentPattern().Matches(instructions)
            .Where(match => match.Groups[1].Value.Contains(role, StringComparison.OrdinalIgnoreCase))
            .MinBy(match => hadItBefore.Contains(match.Groups[2].Value, StringComparison.Ordinal))
            ?.Groups[2].Value
        ?? throw new InvalidOperationException($"Nobody in this team is a {role}.");

    [GeneratedRegex(@"^Job: (\w+)", RegexOptions.Multiline)]
    private static partial Regex PurposePattern();

    [GeneratedRegex(@"^# The outcome the founder asked for\n([^#]+)", RegexOptions.Multiline)]
    private static partial Regex StatementPattern();

    [GeneratedRegex(@"\(repository ([0-9a-f-]{36})\)$", RegexOptions.Multiline)]
    private static partial Regex RepositoryPattern();

    [GeneratedRegex(@"^\d+\. ", RegexOptions.Multiline)]
    private static partial Regex TaskPattern();

    [GeneratedRegex(@"\(task ([0-9a-f-]{36})\)\n   Check: [^\n]*\n   Agent: nobody yet(?:\n   Had it before: ([^\n]*))?")]
    private static partial Regex UnassignedPattern();

    [GeneratedRegex(@"^Commit to review: ([0-9a-f]{40})", RegexOptions.Multiline)]
    private static partial Regex ReviewPattern();

    [GeneratedRegex(@"^The task ([0-9a-f-]{36}) has reached.*\n.*\$([0-9.]+) at most", RegexOptions.Multiline)]
    private static partial Regex CapPattern();

    [GeneratedRegex(@"^- .+, (.+) \(agent ([0-9a-f-]{36})\)$", RegexOptions.Multiline)]
    private static partial Regex AgentPattern();
}
