using AssemblyPlatform.Authority.Contracts;
using AssemblyPlatform.Data;
using AssemblyPlatform.Organizations.Contracts;
using AssemblyPlatform.Work.Contracts;

namespace AssemblyPlatform.Work;

/// <summary>What an agent wants to do to an outcome, and the permission its role needs for it.</summary>
internal sealed record AgentAction(ActionKind Kind, Permission Needs, Guid OutcomeId, string Details);

/// <summary>Applies the rules that hold for every agent request, whatever it asks for.</summary>
internal sealed class AgentRequests(
    WorkDbContext database,
    DatabaseTransaction transaction,
    IOrganizationDirectory organizations,
    IRolePermissions permissions)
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

                var refusal = await TryAsync(agent, action, change, cancellationToken);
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

    private async Task<string?> TryAsync(
        AgentRole agent,
        AgentAction action,
        Func<Outcome, Task<string?>> change,
        CancellationToken cancellationToken)
    {
        if (!await permissions.AllowAsync(agent.RoleId, action.Needs, cancellationToken))
        {
            return $"This role does not have the permission {action.Needs}.";
        }

        // An outcome of another team is reported as missing, so its existence does not leak.
        var outcome = await database.Outcomes.FindAsync([action.OutcomeId], cancellationToken);
        if (outcome is null || !await organizations.WorksOnAsync(agent.TeamId, outcome.ProjectId, cancellationToken))
        {
            return "There is no such outcome.";
        }

        return outcome.IsClosed ? "The founder has closed this outcome." : await change(outcome);
    }

    private static bool Repeats(RecordedRequest earlier, AgentRequest request, AgentAction action) =>
        earlier.AgentId == request.AgentId
        && earlier.OutcomeId == action.OutcomeId
        && earlier.Action == action.Kind
        && earlier.Details == action.Details;
}
