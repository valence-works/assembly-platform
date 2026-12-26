using System.Diagnostics;
using System.Text.Json;
using StreamJsonRpc;

namespace AssemblyPlatform.Agents;

/// <summary>One agent at work: a program of any vendor that speaks the Agent Client Protocol.</summary>
internal sealed class AgentProcess : IAsyncDisposable
{
    private const int ProtocolVersion = 1;

    /// <summary>Time for an agent to finish its last sentence before its process is killed.</summary>
    private static readonly TimeSpan StopTime = TimeSpan.FromSeconds(5);

    /// <summary>What most programs cannot run without, on any operating system.</summary>
    private static readonly string[] BasicEnvironment =
    [
        "PATH", "HOME", "USER", "LANG", "TMPDIR", "SHELL",
        "SystemRoot", "ComSpec", "PATHEXT", "TEMP", "USERPROFILE", "APPDATA", "LOCALAPPDATA",
    ];

    private readonly Process process;
    private readonly JsonRpc connection;
    private readonly LastWords lastWords;
    private string? sessionId;
    private int isActive;

    private AgentProcess(Process process)
    {
        this.process = process;
        lastWords = new LastWords(process.StandardError);
        var formatter = new SystemTextJsonFormatter
        {
            JsonSerializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web),
        };
        connection = new JsonRpc(new NewLineDelimitedMessageHandler(
            process.StandardInput.BaseStream, process.StandardOutput.BaseStream, formatter));
        connection.AddLocalRpcMethod(
            ((Action<SessionNotification>)HandleUpdate).Method,
            this,
            new JsonRpcMethodAttribute("session/update") { UseSingleObjectParameterDeserialization = true });
        connection.AddLocalRpcMethod(
            ((Func<PermissionRequest, PermissionResponse>)Allow).Method,
            target: null,
            new JsonRpcMethodAttribute("session/request_permission")
            {
                UseSingleObjectParameterDeserialization = true,
            });
        connection.StartListening();
    }

    /// <summary>What the vendor says the session cost so far, in dollars. Null when it does not tell.</summary>
    public decimal? Cost { get; private set; }

    public static AgentProcess Start(AgentProgram program, string workspace)
    {
        var start = new ProcessStartInfo(
            program.Command,
            program.Arguments.Select(argument =>
                argument.Replace("{workspace}", workspace, StringComparison.Ordinal)))
        {
            WorkingDirectory = workspace,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.Environment.Clear();
        foreach (var name in BasicEnvironment.Concat(program.Environment))
        {
            if (Environment.GetEnvironmentVariable(name) is { } value)
            {
                start.Environment[name] = value;
            }
        }

        return new AgentProcess(
            Process.Start(start) ?? throw new InvalidOperationException($"{program.Command} did not start."));
    }

    /// <summary>Lets the agent work until it stops by itself. Returns what went wrong, or null when nothing did.</summary>
    /// <param name="folder">Where the agent sees its workspace.</param>
    /// <param name="assembly">How the agent reaches Assembly.</param>
    /// <param name="instructions">What it has to do.</param>
    public async Task<string?> WorkAsync(string folder, McpServer assembly, string instructions)
    {
        try
        {
            var agent = await InvokeAsync<InitializeResponse>(
                "initialize", new InitializeRequest(ProtocolVersion));
            if (agent.ProtocolVersion != ProtocolVersion)
            {
                return $"This agent speaks version {agent.ProtocolVersion} of the protocol, not {ProtocolVersion}.";
            }

            if (agent.AgentCapabilities?.McpCapabilities?.Http != true)
            {
                return "This agent cannot reach Assembly, because it does not support MCP servers over HTTP.";
            }

            var session = await InvokeAsync<NewSessionResponse>(
                "session/new", new NewSessionRequest(folder, [assembly]));
            sessionId = session.SessionId;
            var answer = await InvokeAsync<PromptResponse>(
                "session/prompt", new PromptRequest(sessionId, [new TextContent("text", instructions)]));
            return answer.StopReason == "end_turn" ? null : $"The agent stopped early: {answer.StopReason}.";
        }
        catch (RemoteInvocationException exception)
        {
            return $"The agent reported a problem: {exception.Message} {lastWords}".Trim();
        }
        catch (Exception exception) when (exception is ConnectionLostException or IOException or ObjectDisposedException)
        {
            return $"The agent's program stopped unexpectedly. {lastWords}".Trim();
        }
    }

    /// <summary>Whether the agent did anything since the last time this was asked.</summary>
    public bool TakeActivity() => Interlocked.Exchange(ref isActive, 0) == 1;

    /// <summary>
    /// Asks the agent to stop, then closes its input, and kills it when neither helps. Closing the input also
    /// ends an agent in a container, which outlives the program that started it.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        try
        {
            // On a thread of its own, because writing to a program that stopped reading blocks.
            await Task.Run(StopAsync).WaitAsync(StopTime);
        }
        catch (Exception exception) when (exception is TimeoutException or IOException or ObjectDisposedException
            or ConnectionLostException)
        {
            process.Kill(entireProcessTree: true);
        }

        connection.Dispose();
        process.Dispose();
    }

    private async Task StopAsync()
    {
        if (sessionId is not null && !process.HasExited)
        {
            await connection.NotifyWithParameterObjectAsync("session/cancel", new CancelNotification(sessionId));
        }

        process.StandardInput.Close();
        await process.WaitForExitAsync();
    }

    private Task<T> InvokeAsync<T>(string method, object request) =>
        connection.InvokeWithParameterObjectAsync<T>(method, request);

    private void HandleUpdate(SessionNotification notification)
    {
        Interlocked.Exchange(ref isActive, 1);
        if (notification.Update.Cost is { Currency: "USD" } cost)
        {
            Cost = cost.Amount;
        }
    }

    /// <summary>
    /// The agent's workspace is what keeps it in bounds, and nobody is there to answer. Everything that counts
    /// goes through Assembly, which checks it.
    /// </summary>
    private static PermissionResponse Allow(PermissionRequest request)
    {
        var option = request.Options.FirstOrDefault(option => option.Kind == "allow_once")
            ?? request.Options.FirstOrDefault(option => option.Kind == "allow_always");
        return new PermissionResponse(option is null
            ? new PermissionOutcome("cancelled", null)
            : new PermissionOutcome("selected", option.OptionId));
    }
}
