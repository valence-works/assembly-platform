using AssemblyPlatform.Work.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

/// <summary>
/// An outcome as the founder sees it. NeedsYou is what only the founder can do now, Question the one question that
/// waits for an answer, and Wait what still has to be merged before this can start. IsMergedByFounder says that
/// Assembly does not merge the result once it is accepted.
/// </summary>
internal sealed record OutcomeResponse(
    Guid Id,
    Guid ProjectId,
    string Statement,
    OutcomeState State,
    FounderCall? NeedsYou,
    OpenQuestion? Question,
    IReadOnlyList<TaskSummary> Tasks,
    int PlanNumber,
    string? ResultCommit,
    Guid? RepositoryId,
    Wait? Wait,
    Obstacle? Obstacle,
    bool IsMergedByFounder,
    Delivery? Delivery,
    DateTimeOffset? MergedAt,
    decimal PlanningCap,
    decimal PlanningSpent,
    decimal Spent,
    DateTimeOffset StatedAt);

internal sealed record OpenQuestion(Guid Id, Guid AgentId, string Text);

internal sealed record TaskSummary(Guid Id, string Title, TaskState State, Guid? AgentId);

/// <summary>Everything the founder sees of the outcomes of an organization at a glance.</summary>
internal sealed class OutcomeOverview(WorkDbContext database)
{
    public async Task<List<OutcomeResponse>> ListAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var outcomes = await database.Outcomes
            .AsNoTracking()
            .Where(outcome => outcome.OrganizationId == organizationId)
            .OrderByDescending(outcome => outcome.StatedAt)
            .ToListAsync(cancellationToken);
        var ids = outcomes.ConvertAll(outcome => outcome.Id);
        var tasks = (await database.ListProgressAsync(ids, cancellationToken)).ToLookup(task => task.OutcomeId);
        var questions = await database.Questions
            .Where(question => ids.Contains(question.OutcomeId) && question.Answer == null)
            .ToDictionaryAsync(
                question => question.OutcomeId,
                question => new OpenQuestion(question.Id, question.AskedBy, question.Text),
                cancellationToken);
        var spending = await database.Sessions
            .Where(session => ids.Contains(session.OutcomeId))
            .GroupBy(session => session.OutcomeId)
            .Select(sessions => new Spending(
                sessions.Key,
                sessions.Where(session => session.TaskId == null).Sum(session => session.Spent),
                sessions.Sum(session => session.Spent)))
            .ToDictionaryAsync(spent => spent.OutcomeId, cancellationToken);

        var merged = outcomes.Where(outcome => outcome.MergedAt is not null).Select(outcome => outcome.Id).ToHashSet();

        return outcomes.ConvertAll(outcome => Describe(
            outcome,
            outcome.Wait is { } wait && !merged.Contains(wait.OutcomeId) ? wait : null,
            [.. tasks[outcome.Id]],
            questions.GetValueOrDefault(outcome.Id),
            spending.GetValueOrDefault(outcome.Id)));
    }

    private static OutcomeResponse Describe(
        Outcome outcome,
        Wait? wait,
        List<TaskProgress> tasks,
        OpenQuestion? question,
        Spending? spending) =>
        new(
            outcome.Id,
            outcome.ProjectId,
            outcome.Statement,
            outcome.State,
            FounderCalls.Find(outcome, question is not null),
            question,
            tasks.ConvertAll(task => new TaskSummary(task.Id, task.Title, task.FindState(outcome, tasks), task.AgentId)),
            outcome.PlanNumber,
            outcome.ResultCommit,
            outcome.RepositoryId,
            wait,
            outcome.Obstacle,
            FounderCalls.IsMergedByFounder(outcome),
            outcome.Delivery,
            outcome.MergedAt,
            outcome.PlanningCap,
            spending?.Planning ?? 0,
            spending?.Total ?? 0,
            outcome.StatedAt);

    private sealed record Spending(Guid OutcomeId, decimal Planning, decimal Total);
}
