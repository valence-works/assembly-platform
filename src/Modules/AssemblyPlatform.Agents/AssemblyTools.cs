using System.ComponentModel;
using System.Security.Cryptography;
using System.Text.Json;
using AssemblyPlatform.Repositories.Contracts;
using AssemblyPlatform.Work.Contracts;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace AssemblyPlatform.Agents;

/// <summary>
/// Everything an agent can do in Assembly, offered over the Model Context Protocol. The key an agent signs in
/// with says which session it speaks for. The rules are Assembly's, whatever an agent asks.
/// </summary>
internal sealed class AssemblyTools(
    IHttpContextAccessor http,
    AgentRuns runs,
    ISourceCode sourceCode,
    ISessionActions actions)
{
    public const string Path = "/agents/mcp";

    [McpServerTool(Name = "plan")]
    [Description("Splits the outcome into tasks that are done in the given order. Each task is reviewed on its own.")]
    public Task<string> PlanAsync(
        RequestContext<CallToolRequestParams> call,
        [Description("The tasks, each with a title and a check that tells a reviewer when it is done.")]
        PlannedTask[] tasks,
        [Description("The id of the repository to work in. Leave out when the project has one.")]
        Guid? repositoryId = null,
        [Description("Another outcome that has to be done first, with the reason. Leave out when there is none.")]
        WaitFor? waitFor = null,
        CancellationToken cancellationToken = default) =>
        AnswerAsync(call, (_, request) =>
            actions.PlanAsync(request, new OutcomePlan(tasks, repositoryId, waitFor), cancellationToken));

    [McpServerTool(Name = "assign")]
    [Description("Offers a task to an agent of the team.")]
    public Task<string> AssignAsync(
        RequestContext<CallToolRequestParams> call,
        Guid taskId,
        Guid agentId,
        CancellationToken cancellationToken = default) =>
        AnswerAsync(call, (_, request) => actions.AssignAsync(request, taskId, agentId, cancellationToken));

    [McpServerTool(Name = "accept_assignment")]
    [Description("Takes over the task you were offered. Do this before you start.")]
    public Task<string> AcceptAssignmentAsync(
        RequestContext<CallToolRequestParams> call,
        CancellationToken cancellationToken = default) =>
        AnswerAsync(call, (_, request) => actions.AcceptAssignmentAsync(request, cancellationToken));

    [McpServerTool(Name = "submit")]
    [Description("Hands in your work on the task for review. Commit it first.")]
    public Task<string> SubmitAsync(
        RequestContext<CallToolRequestParams> call,
        [Description("The full hash of the commit.")] string commit,
        [Description("What you did and how you checked it.")] string summary,
        CancellationToken cancellationToken = default) =>
        AnswerAsync(call, async (agent, request) =>
            await KeepAsync(agent, commit, cancellationToken) is { } refusal
                ? new ActionAnswer(refusal)
                : await actions.SubmitAsync(request, commit, summary, cancellationToken));

    [McpServerTool(Name = "report_finding")]
    [Description("Sends the version you review back, with one problem that has to be fixed.")]
    public Task<string> ReportFindingAsync(
        RequestContext<CallToolRequestParams> call,
        [Description("The full hash of the commit you reviewed.")] string commit,
        [Description("What is wrong, where, and how to see it.")] string finding,
        CancellationToken cancellationToken = default) =>
        AnswerAsync(call, (_, request) =>
            actions.ReportFindingAsync(request, commit, finding, cancellationToken));

    [McpServerTool(Name = "approve_review")]
    [Description("Approves the version you review.")]
    public Task<string> ApproveReviewAsync(
        RequestContext<CallToolRequestParams> call,
        [Description("The full hash of the commit you reviewed.")] string commit,
        [Description("What you checked and what you saw.")] string approval,
        CancellationToken cancellationToken = default) =>
        AnswerAsync(call, (_, request) =>
            actions.ApproveReviewAsync(request, commit, approval, cancellationToken));

    [McpServerTool(Name = "raise_cap")]
    [Description("Raises what agents may spend on a task together, in dollars.")]
    public Task<string> RaiseCapAsync(
        RequestContext<CallToolRequestParams> call,
        Guid taskId,
        decimal cap,
        CancellationToken cancellationToken = default) =>
        AnswerAsync(call, (_, request) => actions.RaiseCapAsync(request, taskId, cap, cancellationToken));

    [McpServerTool(Name = "ask_founder")]
    [Description("Asks the founder something nobody else can answer. The work stops until there is an answer, "
        + "which you get when you are started again.")]
    public Task<string> AskFounderAsync(
        RequestContext<CallToolRequestParams> call,
        string question,
        CancellationToken cancellationToken = default) =>
        AnswerAsync(call, (_, request) => actions.AskFounderAsync(request, question, cancellationToken));

    private async Task<string> AnswerAsync(
        RequestContext<CallToolRequestParams> call,
        Func<SignedInAgent, SessionRequest, Task<ActionAnswer>> action)
    {
        const string scheme = "Bearer ";
        var header = http.HttpContext?.Request.Headers.Authorization.ToString() ?? "";
        var key = header.StartsWith(scheme, StringComparison.OrdinalIgnoreCase) ? header[scheme.Length..] : "";
        if (runs.Find(key) is not { } agent)
        {
            return "Refused: this session has ended. Stop working.";
        }

        var answer = await action(agent, new SessionRequest(IdentifyRequest(key, call), agent.SessionId));
        return answer.Refusal is { } refusal ? $"Refused: {refusal}" : "Done.";
    }

    /// <summary>
    /// The same message always gets the same id, so when an agent sends one again because the answer got lost,
    /// nothing happens twice. Its number alone would not do, because agents may start counting again.
    /// </summary>
    private static Guid IdentifyRequest(string key, RequestContext<CallToolRequestParams> call)
    {
        var message = JsonSerializer.SerializeToUtf8Bytes(
            new[] { key, call.JsonRpcRequest.Id.ToString(), JsonSerializer.Serialize(call.Params) });
        return new Guid(SHA256.HashData(message).AsSpan(0, 16));
    }

    private Task<string?> KeepAsync(SignedInAgent agent, string commit, CancellationToken cancellationToken) =>
        agent.Workspace.Repositories.TryGetValue(".", out var repository)
            ? sourceCode.KeepAsync(
                repository.Id, agent.Workspace.Folder, commit, agent.Briefing.StartCommit, cancellationToken)
            : Task.FromResult<string?>("There is no code to submit in this session.");
}
