namespace AssemblyPlatform.Work.Contracts;

/// <summary>What whoever runs the agents reports about a session.</summary>
public interface IAgentSessions
{
    /// <summary>
    /// Ends a session and decides what happens next. Ending one that already ended changes nothing.
    /// </summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="problem">What went wrong, or null when the agent stopped by itself.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    Task EndAsync(Guid sessionId, string? problem, CancellationToken cancellationToken);
}
