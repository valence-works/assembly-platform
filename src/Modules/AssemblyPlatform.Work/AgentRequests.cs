using AssemblyPlatform.Authority.Contracts;
using AssemblyPlatform.Data;
using AssemblyPlatform.Organizations.Contracts;
using AssemblyPlatform.Work.Contracts;

namespace AssemblyPlatform.Work;

/// <summary>What an agent asks Assembly to do.</summary>
/// <param name="Kind">What it wants to do.</param>
/// <param name="Needs">The permission its role needs.</param>
/// <param name="OutcomeId">The outcome it is about.</param>
/// <param name="Details">Everything it asked, as JSON.</param>
/// <param name="TaskId">The task it is about, or null when that is the outcome as a whole.</param>
/// <param name="Text">What it wrote, for the founder to read.</param>
internal sealed record AgentAction(
    ActionKind Kind,
    Permission Needs,
    Guid OutcomeId,
    string Details,
    Guid? TaskId = null,
    string? Text = null);

/// <summary>Applies the rules that hold for every agent request, whatever it asks for.</summary>
internal sealed class AgentRequests(
    WorkDbContext database,
    DatabaseTransaction transaction,
    IOrganizationDirectory organizations,
    IRolePermissions permissions,
    History history)
{
    /// <summary>
    /// Runs <paramref name="change"/> if the agent may do this. The change returns why it refuses, and
    /// must not touch anything in that case, because the refusal itself is saved.
    /// </summary>
    public Task<ActionAnswer> AnswerAsync(
        AgentRequest request,
        AgentAction action,
        Func<Outcome, Task<string?>> change,
        CancellationToken cancellationToken)
    {
        if (action.Details.Length > RecordedRequest.MaximumDetailsLength)
        {
            return Task.FromResult(new ActionAnswer("This request is too large."));
        }

        return transaction.RunExclusiveAsync(
            request.Id,
            async () =>
            {
                // Requests about one outcome run one at a time, so each sees what the previous one changed.
                await transaction.LockAsync(action.OutcomeId, cancellationToken);
                var earlier = await database.Requests.FindAsync([request.Id], cancellationToken);
                if (earlier is not null)
                {
                    return Repeats(earlier, request, action)
                        ? new ActionAnswer(earlier.Refusal)
                        : new ActionAnswer("This request id was already used for something else.");
                }

                var agent = await organizations.FindAgentAsync(request.AgentId, cancellationToken);
                if (agent is null)
                {
                    return new ActionAnswer("There is no such agent.");
                }

                var refusal = await RunAsync(request, agent, action, change, cancellationToken);
                database.Add(new RecordedRequest
                {
                    Id = request.Id,
                    OrganizationId = agent.OrganizationId,
                    AgentId = request.AgentId,
                    OutcomeId = action.OutcomeId,
                    Action = action.Kind,
                    Details = action.Details,
                    Refusal = refusal,
                });
                await database.SaveChangesAsync(cancellationToken);
                return new ActionAnswer(refusal);
            },
            cancellationToken);
    }

    /// <summary>An outcome of another team is reported as missing, so its existence does not leak.</summary>
    private async Task<Outcome?> FindOutcomeAsync(AgentRole agent, Guid id, CancellationToken cancellationToken)
    {
        var outcome = await database.Outcomes.FindAsync([id], cancellationToken);
        return outcome is not null
            && await organizations.WorksOnAsync(agent.TeamId, outcome.ProjectId, cancellationToken)
            ? outcome
            : null;
    }

    private async Task<string?> RunAsync(
        AgentRequest request,
        AgentRole agent,
        AgentAction action,
        Func<Outcome, Task<string?>> change,
        CancellationToken cancellationToken)
    {
        var outcome = await FindOutcomeAsync(agent, action.OutcomeId, cancellationToken);
        if (outcome is null)
        {
            return "There is no such outcome.";
        }

        var refusal = await RefuseAsync(outcome, agent, action, cancellationToken) ?? await change(outcome);
        history.AddRequest(outcome, request.AgentId, action, refusal);
        return refusal;
    }

    private async Task<string?> RefuseAsync(
        Outcome outcome,
        AgentRole agent,
        AgentAction action,
        CancellationToken cancellationToken)
    {
        if (!await permissions.AllowAsync(agent.RoleId, action.Needs, cancellationToken))
        {
            return $"This role does not have the permission {action.Needs}.";
        }

        return outcome.IsClosed ? "The founder has closed this outcome." : null;
    }

    private static bool Repeats(RecordedRequest earlier, AgentRequest request, AgentAction action) =>
        earlier.AgentId == request.AgentId
        && earlier.OutcomeId == action.OutcomeId
        && earlier.Action == action.Kind
        && earlier.Details == action.Details;
}
