using System.Text.Json;
using AssemblyPlatform.Work.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal sealed class SessionBriefings(WorkDbContext database) : ISessionBriefings
{
    public Task<List<ActiveSession>> ListActiveAsync(CancellationToken cancellationToken) =>
        database.Sessions
            .Where(session => session.State == SessionState.Active)
            .OrderBy(session => session.StartedAt)
            .Select(session => new ActiveSession(session.Id, session.AgentId, session.Spent))
            .ToListAsync(cancellationToken);

    public async Task<SessionBriefing?> FindAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var session = await database.Sessions
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == sessionId, cancellationToken);
        if (session is null)
        {
            return null;
        }

        var outcome = await database.Outcomes
            .AsNoTracking()
            .SingleAsync(o => o.Id == session.OutcomeId, cancellationToken);
        var tasks = await ListTasksAsync(outcome.Id, cancellationToken);
        return new SessionBriefing
        {
            AgentId = session.AgentId,
            Purpose = session.Purpose,

            // The lead's own session is not about a task, so that raising a cap does not count towards it.
            TaskId = session.Purpose == SessionPurpose.RaiseCap ? tasks[session.Round - 1].Id : session.TaskId,
            OutcomeId = outcome.Id,
            ProjectId = outcome.ProjectId,
            Statement = outcome.Statement,
            RepositoryId = outcome.RepositoryId,
            StartCommit = await FindStartCommitAsync(outcome.Id, cancellationToken),
            LeadMayRaiseCapTo = outcome.Rules.LeadMayRaiseCapTo,
            Tasks = tasks,
            PlanToChange = await FindPlanToChangeAsync(outcome, cancellationToken),
            FounderWords = await ListFounderWordsAsync(outcome.Id, cancellationToken),
            Questions = await ListQuestionsAsync(outcome.Id, cancellationToken),
            OtherOutcomes = await ListOtherOutcomesAsync(outcome, cancellationToken),
        };
    }

    /// <summary>Its tasks are gone by then, but the request that proposed them is kept.</summary>
    private async Task<OutcomePlan?> FindPlanToChangeAsync(Outcome outcome, CancellationToken cancellationToken)
    {
        var details = await database.Requests
            .Where(request => request.OutcomeId == outcome.Id
                && request.Action == ActionKind.Plan
                && request.Refusal == null)
            .Where(_ => database.Decisions.Any(decision => decision.OutcomeId == outcome.Id
                && decision.Kind == DecisionKind.ChangePlan
                && decision.PlanNumber == outcome.PlanNumber))
            .OrderByDescending(request => request.AnsweredAt)
            .Select(request => request.Details)
            .FirstOrDefaultAsync(cancellationToken);
        return details is null ? null : JsonSerializer.Deserialize<OutcomePlan>(details);
    }

    /// <summary>Tasks build on each other, so the newest approved version holds all earlier ones.</summary>
    private Task<string?> FindStartCommitAsync(Guid outcomeId, CancellationToken cancellationToken) =>
        (from submission in database.Submissions
         join task in database.Tasks on submission.TaskId equals task.Id
         where task.OutcomeId == outcomeId && submission.State == SubmissionState.Approved
         orderby submission.SubmittedAt descending
         select submission.Commit)
        .FirstOrDefaultAsync(cancellationToken);

    private Task<List<BriefedTask>> ListTasksAsync(Guid outcomeId, CancellationToken cancellationToken) =>
        (from task in database.Tasks
         where task.OutcomeId == outcomeId
         orderby task.Position
         let assignment = database.Assignments
             .Where(a => a.TaskId == task.Id && a.State != AssignmentState.Withdrawn)
             .Select(a => new { a.AgentId, a.State })
             .SingleOrDefault()
         select new BriefedTask(
             task.Id,
             task.Title,
             task.Check,
             task.Cap,
             database.Sessions.Where(session => session.TaskId == task.Id).Sum(session => session.Spent),
             assignment == null ? null : assignment.AgentId,
             database.Assignments
                 .Where(a => a.TaskId == task.Id && a.State == AssignmentState.Withdrawn)
                 .Select(a => a.AgentId)
                 .Distinct()
                 .ToList(),
             assignment != null && assignment.State == AssignmentState.Accepted,
             database.Submissions
                 .Where(submission => submission.TaskId == task.Id)
                 .OrderBy(submission => submission.Number)
                 .Select(submission => new BriefedVersion(
                     submission.Commit,
                     submission.Summary,
                     submission.State == SubmissionState.Approved,
                     database.Findings
                         .Where(finding => finding.SubmissionId == submission.Id)
                         .OrderBy(finding => finding.ReportedAt)
                         .Select(finding => finding.Text)
                         .ToList()))
                 .ToList()))
        .ToListAsync(cancellationToken);

    private Task<List<BriefedDecision>> ListFounderWordsAsync(
        Guid outcomeId,
        CancellationToken cancellationToken) =>
        database.Decisions
            .Where(decision => decision.OutcomeId == outcomeId && decision.Words != null)
            .OrderBy(decision => decision.DecidedAt)
            .Select(decision => new BriefedDecision(decision.Kind.ToString(), decision.TaskId, decision.Words!))
            .ToListAsync(cancellationToken);

    private Task<List<BriefedQuestion>> ListQuestionsAsync(Guid outcomeId, CancellationToken cancellationToken) =>
        database.Questions
            .Where(question => question.OutcomeId == outcomeId)
            .OrderBy(question => question.AskedAt)
            .Select(question => new BriefedQuestion(question.Text, question.Answer))
            .ToListAsync(cancellationToken);

    private Task<List<BriefedOutcome>> ListOtherOutcomesAsync(Outcome outcome, CancellationToken cancellationToken) =>
        database.Outcomes
            .Where(other => other.ProjectId == outcome.ProjectId
                && other.Id != outcome.Id
                && other.MergedAt == null
                && other.State != OutcomeState.Rejected)
            .OrderBy(other => other.StatedAt)
            .Select(other => new BriefedOutcome(other.Id, other.Statement))
            .ToListAsync(cancellationToken);
}
