using AssemblyPlatform.Authority.Contracts;
using AssemblyPlatform.Organizations.Contracts;
using AssemblyPlatform.Work.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

/// <summary>Work that an agent has to do now.</summary>
internal sealed record NextStep(Guid AgentId, SessionPurpose Purpose, Guid? TaskId, int Round);

/// <param name="Steps">What agents have to do now. Empty when it is the founder's turn.</param>
/// <param name="Obstacle">What keeps the outcome from moving, for the founder to solve. Null when nothing does.</param>
internal sealed record NextStepsAnswer(IReadOnlyList<NextStep> Steps, Obstacle? Obstacle);

/// <summary>Reads from the record alone what has to happen next, so nothing is forgotten after a restart.</summary>
internal sealed class NextSteps(
    WorkDbContext database,
    IOrganizationDirectory organizations,
    IRolePermissions permissions)
{
    public async Task<NextStepsAnswer> FindAsync(Outcome outcome, CancellationToken cancellationToken)
    {
        // Everyone waits, because the answer may change the work and there is one open question at a time.
        if (await database.Questions.AnyAsync(
                question => question.OutcomeId == outcome.Id && question.Answer == null,
                cancellationToken))
        {
            return new NextStepsAnswer([], null);
        }

        return outcome.State switch
        {
            OutcomeState.WaitingForPlan => await FindPlanStepAsync(outcome, cancellationToken),
            OutcomeState.InProgress => await FindWaitAsync(outcome, cancellationToken)
                ?? await FindTaskStepsAsync(outcome, cancellationToken),
            _ => new NextStepsAnswer([], null),
        };
    }

    private async Task<NextStepsAnswer> FindPlanStepAsync(Outcome outcome, CancellationToken cancellationToken)
    {
        var repositories = await organizations.ListRepositoriesAsync(outcome.ProjectId, cancellationToken);
        return repositories.Count == 0
            ? new NextStepsAnswer(
                [], new Obstacle(ObstacleKind.NoRepository, null, "This project has no repository."))
            : await FindLeadStepAsync(outcome, SessionPurpose.Plan, outcome.PlanNumber + 1, cancellationToken);
    }

    /// <summary>Returns null when there is nothing to wait for, or no longer.</summary>
    private async Task<NextStepsAnswer?> FindWaitAsync(Outcome outcome, CancellationToken cancellationToken)
    {
        if (outcome.Wait is null)
        {
            return null;
        }

        // Accepted is not enough: this one has to build on the code of the other.
        var other = await database.Outcomes
            .Where(o => o.Id == outcome.Wait.OutcomeId)
            .Select(o => new { o.State, o.MergedAt })
            .SingleAsync(cancellationToken);
        if (other.MergedAt is not null)
        {
            return null;
        }

        return new NextStepsAnswer(
            [],
            other.State == OutcomeState.Rejected
                ? new Obstacle(ObstacleKind.WaitsInVain, null, "The outcome this one waits for was rejected.")
                : null);
    }

    private async Task<NextStepsAnswer> FindTaskStepsAsync(Outcome outcome, CancellationToken cancellationToken)
    {
        var tasks = await ListTasksAsync(outcome.Id, cancellationToken);
        var unassigned = tasks.Count(task => task.AgentId is null);
        var assigning = unassigned > 0
            ? await FindLeadStepAsync(outcome, SessionPurpose.Assign, unassigned, cancellationToken)
            : new NextStepsAnswer([], null);

        // One task at a time, because each builds on the code of the one before.
        var current = tasks.Find(task => task.State != SubmissionState.Approved);
        if (current is not { AgentId: { } builder })
        {
            return assigning;
        }

        var doing = current.State == SubmissionState.InReview
            ? await FindReviewStepAsync(outcome, current, cancellationToken)
            : new NextStepsAnswer(
                [new NextStep(builder, SessionPurpose.Build, current.Id, current.Versions + 1)], null);
        return new NextStepsAnswer([.. assigning.Steps, .. doing.Steps], assigning.Obstacle ?? doing.Obstacle);
    }

    private async Task<NextStepsAnswer> FindLeadStepAsync(
        Outcome outcome,
        SessionPurpose purpose,
        int round,
        CancellationToken cancellationToken) =>
        await organizations.FindLeadAsync(outcome.ProjectId, cancellationToken) is { } lead
            ? new NextStepsAnswer([new NextStep(lead, purpose, null, round)], null)
            : new NextStepsAnswer([], new Obstacle(ObstacleKind.NoLead, null, "This team has no lead."));

    /// <summary>Everyone who built a version is left out. Permissions decide which of the others may review.</summary>
    private async Task<NextStepsAnswer> FindReviewStepAsync(
        Outcome outcome,
        TaskProgress task,
        CancellationToken cancellationToken)
    {
        var builders = await database.Submissions
            .Where(submission => submission.TaskId == task.Id)
            .Select(submission => submission.AgentId)
            .ToListAsync(cancellationToken);
        foreach (var agent in await organizations.ListAgentsAsync(outcome.ProjectId, cancellationToken))
        {
            if (!builders.Contains(agent.Id)
                && await permissions.AllowAsync(agent.RoleId, Permission.ApproveReview, cancellationToken)
                && await permissions.AllowAsync(agent.RoleId, Permission.ReportFinding, cancellationToken))
            {
                return new NextStepsAnswer(
                    [new NextStep(agent.Id, SessionPurpose.Review, task.Id, task.Versions)], null);
            }
        }

        return new NextStepsAnswer(
            [],
            new Obstacle(
                ObstacleKind.NoReviewer, task.Id, $"No other agent of this team may review \"{task.Title}\"."));
    }

    private Task<List<TaskProgress>> ListTasksAsync(Guid outcomeId, CancellationToken cancellationToken) =>
        database.Tasks
            .Where(task => task.OutcomeId == outcomeId)
            .OrderBy(task => task.Position)
            .Select(task => new TaskProgress(
                task.Id,
                task.Title,
                database.Assignments
                    .Where(assignment => assignment.TaskId == task.Id
                        && assignment.State != AssignmentState.Withdrawn)
                    .Select(assignment => (Guid?)assignment.AgentId)
                    .SingleOrDefault(),
                database.Submissions.Count(submission => submission.TaskId == task.Id),
                database.Submissions
                    .Where(submission => submission.TaskId == task.Id)
                    .OrderByDescending(submission => submission.Number)
                    .Select(submission => (SubmissionState?)submission.State)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);

    /// <summary>A task, who has it, and how its newest version is doing.</summary>
    private sealed record TaskProgress(Guid Id, string Title, Guid? AgentId, int Versions, SubmissionState? State);
}
