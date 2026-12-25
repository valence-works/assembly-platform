namespace AssemblyPlatform.Work;

/// <summary>One exact version of a task. What is said about it never counts for another commit.</summary>
/// <param name="OutcomeId">The outcome the task belongs to.</param>
/// <param name="TaskId">The task.</param>
/// <param name="Commit">The full commit hash.</param>
internal sealed record TaskVersion(Guid OutcomeId, Guid TaskId, string Commit);
