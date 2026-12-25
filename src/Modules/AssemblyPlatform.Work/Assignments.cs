using AssemblyPlatform.Authority.Contracts;
using AssemblyPlatform.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

/// <summary>Hands tasks to agents. Each method returns why it refuses, or null when it is done.</summary>
internal sealed class Assignments(
    WorkDbContext database,
    IOrganizationDirectory organizations,
    IRolePermissions permissions)
{
    /// <summary>Offers a task to an agent. An offer nobody accepted yet is withdrawn.</summary>
    public async Task<string?> OfferAsync(
        Outcome outcome,
        Guid taskId,
        Guid assignedBy,
        Guid agentId,
        CancellationToken cancellationToken)
    {
        if (!await HasTaskAsync(outcome, taskId, cancellationToken))
        {
            return "There is no such task.";
        }

        if (outcome.State != OutcomeState.InProgress)
        {
            return "This outcome has no approved plan to work on.";
        }

        var agent = await organizations.FindAgentAsync(agentId, cancellationToken);
        if (agent is null || !await organizations.WorksOnAsync(agent.TeamId, outcome.ProjectId, cancellationToken))
        {
            return "There is no such agent.";
        }

        if (!await permissions.AllowAsync(agent.RoleId, Permission.Submit, cancellationToken))
        {
            return "That agent's role may not submit work.";
        }

        var current = await FindCurrentAsync(taskId, cancellationToken);
        if (current?.State == AssignmentState.Accepted)
        {
            return "An agent has already accepted this task.";
        }

        current?.Withdraw();
        database.Add(new Assignment
        {
            Id = Guid.NewGuid(),
            TaskId = taskId,
            AgentId = agentId,
            AssignedBy = assignedBy,
        });
        return null;
    }

    public async Task<string?> AcceptAsync(
        Outcome outcome,
        Guid taskId,
        Guid agentId,
        CancellationToken cancellationToken)
    {
        var current = await HasTaskAsync(outcome, taskId, cancellationToken)
            ? await FindCurrentAsync(taskId, cancellationToken)
            : null;
        if (current?.State != AssignmentState.Offered || current.AgentId != agentId)
        {
            return "This task is not offered to you.";
        }

        current.Accept();
        return null;
    }

    private Task<bool> HasTaskAsync(Outcome outcome, Guid taskId, CancellationToken cancellationToken) =>
        database.Tasks.AnyAsync(task => task.Id == taskId && task.OutcomeId == outcome.Id, cancellationToken);

    private Task<Assignment?> FindCurrentAsync(Guid taskId, CancellationToken cancellationToken) =>
        database.Assignments.SingleOrDefaultAsync(
            assignment => assignment.TaskId == taskId && assignment.State != AssignmentState.Withdrawn,
            cancellationToken);
}
