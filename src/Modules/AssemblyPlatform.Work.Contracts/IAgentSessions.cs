namespace AssemblyPlatform.Work.Contracts;

/// <summary>What whoever runs the agents reports about a session.</summary>
public interface IAgentSessions
{
    /// <summary>
    /// Call this at least once a minute while an agent works. Returns false when the agent has to stop,
    /// because its session ended, it reached the spending cap or the founder paused all work.
    /// </summary>
    Task<bool> ReportAsync(Guid sessionId, SessionReport report, CancellationToken cancellationToken);

    /// <summary>
    /// Ends a session and decides what happens next. For one that already ended only the cost still counts.
    /// </summary>
    Task EndAsync(Guid sessionId, SessionEnd ending, CancellationToken cancellationToken);
}

/// <param name="Spent">What the session cost so far, in dollars. An estimate when the vendor tells nothing.</param>
/// <param name="WasActive">Whether the agent did anything since the last report.</param>
public sealed record SessionReport(decimal Spent, bool WasActive);

/// <param name="Spent">What the whole session cost, in dollars. An estimate when the vendor tells nothing.</param>
/// <param name="Problem">What went wrong, or null when the agent stopped by itself.</param>
public sealed record SessionEnd(decimal Spent, string? Problem);
