namespace AssemblyPlatform.Work.Contracts;

/// <summary>What whoever runs the agents reports about a session.</summary>
public interface IAgentSessions
{
    /// <summary>
    /// Call this at least once a minute while an agent works. Returns false when the agent has to stop,
    /// because its session ended or it reached the spending cap.
    /// </summary>
    Task<bool> ReportAsync(Guid sessionId, SessionReport report, CancellationToken cancellationToken);

    /// <summary>
    /// Ends a session and decides what happens next. Ending one that already ended changes nothing.
    /// </summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="problem">What went wrong, or null when the agent stopped by itself.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    Task EndAsync(Guid sessionId, string? problem, CancellationToken cancellationToken);
}

/// <param name="Spent">What the session cost so far, in dollars. An estimate when the vendor tells nothing.</param>
/// <param name="WasActive">Whether the agent did anything since the last report.</param>
public sealed record SessionReport(decimal Spent, bool WasActive);
