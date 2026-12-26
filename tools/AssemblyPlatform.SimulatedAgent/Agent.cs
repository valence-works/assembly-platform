using System.Text.Json;
using ModelContextProtocol.Client;
using StreamJsonRpc;

namespace AssemblyPlatform.SimulatedAgent;

/// <summary>The side of the Agent Client Protocol that every vendor's agent has.</summary>
internal sealed class Agent(JsonRpc connection, Habits habits) : IDisposable
{
    private const string SessionId = "simulated";

    private readonly CancellationTokenSource stopping = new();
    private NewSession? session;

    [JsonRpcMethod("initialize")]
    public static object Initialize(JsonElement _) => new
    {
        protocolVersion = 1,
        agentCapabilities = new { mcpCapabilities = new { http = true } },
    };

    [JsonRpcMethod("session/new")]
    public object StartSession(NewSession request)
    {
        session = request;
        return new { sessionId = SessionId };
    }

    [JsonRpcMethod("session/prompt")]
    public async Task<object> PromptAsync(Prompt request)
    {
        await TellAsync(new { sessionUpdate = "agent_message_chunk", content = new { type = "text", text = "Started." } });
        if (habits.Cost is { } amount)
        {
            var cost = new { amount, currency = "USD" };
            await TellAsync(new { sessionUpdate = "usage_update", used = 1000, size = 200_000, cost });
        }

        try
        {
            await WorkAsync(string.Concat(request.Content.Select(content => content.Text)));
            return new { stopReason = "end_turn" };
        }
        catch (OperationCanceledException)
        {
            return new { stopReason = "cancelled" };
        }
    }

    [JsonRpcMethod("session/cancel")]
    public Task CancelAsync(JsonElement _) => stopping.CancelAsync();

    private async Task WorkAsync(string instructions)
    {
        while (habits.NeverStops)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(200), stopping.Token);
            await TellAsync(new { sessionUpdate = "agent_thought_chunk", content = new { type = "text", text = "Hm." } });
        }

        if (habits.IsIdle)
        {
            return;
        }

        var server = session!.McpServers.Single();
        await using var assembly = await McpClient.CreateAsync(
            new HttpClientTransport(new HttpClientTransportOptions
            {
                Endpoint = server.Url,
                AdditionalHeaders = server.Headers.ToDictionary(header => header.Name, header => header.Value),
            }),
            cancellationToken: stopping.Token);
        await new Script(assembly, session.Cwd, habits).FollowAsync(new Job(instructions), stopping.Token);
    }

    public void Dispose() => stopping.Dispose();

    private Task TellAsync(object update) =>
        connection.NotifyWithParameterObjectAsync("session/update", new { sessionId = SessionId, update });
}

internal sealed record NewSession(string Cwd, IReadOnlyList<McpServer> McpServers);

internal sealed record McpServer(Uri Url, IReadOnlyList<Header> Headers);

internal sealed record Header(string Name, string Value);

internal sealed record Prompt([property: System.Text.Json.Serialization.JsonPropertyName("prompt")] IReadOnlyList<Content> Content);

internal sealed record Content(string Text);
