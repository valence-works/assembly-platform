namespace AssemblyPlatform.Agents;

// The messages of the Agent Client Protocol that Assembly uses, version 1. See https://agentclientprotocol.com.
// Property names are written in camel case, which is what the protocol expects.

/// <summary>Offers agents no help with files or programs: they do that themselves, in their workspace.</summary>
internal sealed record InitializeRequest(int ProtocolVersion);

internal sealed record InitializeResponse(int ProtocolVersion, AgentCapabilities? AgentCapabilities);

internal sealed record AgentCapabilities(McpCapabilities? McpCapabilities);

internal sealed record McpCapabilities(bool Http);

internal sealed record NewSessionRequest(string Cwd, IReadOnlyList<McpServer> McpServers);

internal sealed record McpServer(string Type, string Name, Uri Url, IReadOnlyList<HttpHeader> Headers);

internal sealed record HttpHeader(string Name, string Value);

internal sealed record NewSessionResponse(string SessionId);

internal sealed record PromptRequest(string SessionId, IReadOnlyList<TextContent> Prompt);

internal sealed record TextContent(string Type, string Text);

internal sealed record PromptResponse(string StopReason);

internal sealed record CancelNotification(string SessionId);

/// <summary>Sent for everything an agent does. Only the cost matters here, so the rest stays unread.</summary>
internal sealed record SessionNotification(string SessionId, SessionUpdate Update);

internal sealed record SessionUpdate(SessionCost? Cost);

/// <param name="Amount">Everything the session cost so far.</param>
/// <param name="Currency">Three letters, or something else such as "credits".</param>
internal sealed record SessionCost(decimal Amount, string Currency);

internal sealed record PermissionRequest(IReadOnlyList<PermissionOption> Options);

internal sealed record PermissionOption(string OptionId, string Kind);

internal sealed record PermissionResponse(PermissionOutcome Outcome);

internal sealed record PermissionOutcome(string Outcome, string? OptionId);
