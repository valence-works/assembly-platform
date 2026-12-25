namespace AssemblyPlatform.Work;

/// <param name="Id">Picked by the caller. Sending the same request again returns the first answer.</param>
/// <param name="AgentId">The agent whose session this is.</param>
internal sealed record AgentRequest(Guid Id, Guid AgentId);
