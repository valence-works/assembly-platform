using AssemblyPlatform.Authority.Contracts;
using AssemblyPlatform.Data;
using AssemblyPlatform.Organizations.Contracts;
using AssemblyPlatform.Work.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

/// <summary>What an agent wants to do to an outcome.</summary>
internal sealed record AgentAction(Permission Permission, Guid OutcomeId, string Details);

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
        Func<Outcome, string?> change,
        CancellationToken cancellationToken) =>
        transaction.RunExclusiveAsync(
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
                    Action = action.Permission,
                    Details = action.Details,
                    Refusal = refusal,
                });
                await database.SaveChangesAsync(cancellationToken);
                return new ActionAnswer(refusal);
            },
            cancellationToken);

    private async Task<string?> TryAsync(
        AgentRole agent,
        AgentAction action,
        Func<Outcome, string?> change,
        CancellationToken cancellationToken)
    {
        if (!await permissions.AllowAsync(agent.RoleId, action.Permission, cancellationToken))
        {
            return $"This role does not have the permission {action.Permission}.";
        }

        var outcome = await database.Outcomes.SingleOrDefaultAsync(
            o => o.Id == action.OutcomeId && o.OrganizationId == agent.OrganizationId,
            cancellationToken);
        return outcome is null ? "There is no such outcome." : change(outcome);
    }

    private static bool Repeats(RecordedRequest earlier, AgentRequest request, AgentAction action) =>
        earlier.AgentId == request.AgentId
        && earlier.OutcomeId == action.OutcomeId
        && earlier.Action == action.Permission
        && earlier.Details == action.Details;
}
