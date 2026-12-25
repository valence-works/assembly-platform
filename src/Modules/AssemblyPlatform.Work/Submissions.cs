using AssemblyPlatform.Data;
using AssemblyPlatform.Work.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

/// <summary>Takes in versions of a task and what reviewers say about them.</summary>
/// <remarks>Each method returns why it refuses, or null when it is done.</remarks>
internal sealed class Submissions(WorkDbContext database)
{
    /// <summary>Adds the next version. The version before it no longer counts, reviewed or not.</summary>
    public async Task<string?> SubmitAsync(
        TaskVersion version,
        Guid agentId,
        string summary,
        CancellationToken cancellationToken)
    {
        if (version.Commit.Length != Submission.CommitLength || !version.Commit.All(char.IsAsciiHexDigitLower))
        {
            return $"Name the commit by its full hash of {Submission.CommitLength} lowercase characters.";
        }

        if (!TextColumn.Accepts(summary, Submission.MaximumSummaryLength))
        {
            return $"Describe the change in 1 to {Submission.MaximumSummaryLength} characters.";
        }

        if (!await HoldsTaskAsync(version, agentId, cancellationToken))
        {
            return "This task is not yours.";
        }

        var latest = await FindLatestAsync(version, cancellationToken);
        if (latest?.State == SubmissionState.Approved)
        {
            return "This task already passed its review.";
        }

        // Verdicts name a commit, so a repeated one would leave its findings behind.
        if (await database.Submissions.AnyAsync(
                submission => submission.TaskId == version.TaskId && submission.Commit == version.Commit,
                cancellationToken))
        {
            return "This commit was submitted before. Submit a new one.";
        }

        database.Add(new Submission
        {
            Id = Guid.NewGuid(),
            TaskId = version.TaskId,
            AgentId = agentId,
            Number = (latest?.Number ?? 0) + 1,
            Commit = version.Commit,
            Summary = summary,
        });
        return null;
    }

    public async Task<string?> ReportFindingAsync(
        TaskVersion version,
        Guid reviewerId,
        string finding,
        CancellationToken cancellationToken)
    {
        if (!TextColumn.Accepts(finding, Finding.MaximumTextLength))
        {
            return $"Describe the finding in 1 to {Finding.MaximumTextLength} characters.";
        }

        var latest = await FindLatestAsync(version, cancellationToken);
        var refusal = await RefuseReviewAsync(latest, version, reviewerId, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        latest!.SendBack();
        database.Add(new Finding
        {
            Id = Guid.NewGuid(),
            SubmissionId = latest.Id,
            ReportedBy = reviewerId,
            Text = finding,
        });
        return null;
    }

    /// <summary>When this was the last task to pass, the outcome goes to the founder.</summary>
    public async Task<string?> ApproveAsync(
        Outcome outcome,
        TaskVersion version,
        Guid reviewerId,
        string approval,
        CancellationToken cancellationToken)
    {
        if (!TextColumn.Accepts(approval, Submission.MaximumApprovalLength))
        {
            return $"Say what you checked in 1 to {Submission.MaximumApprovalLength} characters.";
        }

        var latest = await FindLatestAsync(version, cancellationToken);
        var refusal = await RefuseReviewAsync(latest, version, reviewerId, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        if (latest!.State == SubmissionState.SentBack)
        {
            return "This version has a finding. Review the next one.";
        }

        latest.Approve(reviewerId, approval);
        if (!await HasOtherOpenTasksAsync(version, cancellationToken))
        {
            outcome.PresentResult(await FindNewestCommitAsync(outcome, cancellationToken));
        }

        return null;
    }

    private Task<bool> HasOtherOpenTasksAsync(TaskVersion version, CancellationToken cancellationToken) =>
        database.Tasks.AnyAsync(
            task => task.OutcomeId == version.OutcomeId
                && task.Id != version.TaskId
                && !database.Submissions.Any(submission =>
                    submission.TaskId == task.Id && submission.State == SubmissionState.Approved),
            cancellationToken);

    /// <summary>Tasks build on each other, so the newest version of any of them holds them all.</summary>
    private Task<string> FindNewestCommitAsync(Outcome outcome, CancellationToken cancellationToken) =>
        (from submission in database.Submissions
         join task in database.Tasks on submission.TaskId equals task.Id
         where task.OutcomeId == outcome.Id
         orderby submission.SubmittedAt descending
         select submission.Commit)
        .FirstAsync(cancellationToken);

    private async Task<string?> RefuseReviewAsync(
        Submission? latest,
        TaskVersion version,
        Guid reviewerId,
        CancellationToken cancellationToken)
    {
        if (latest?.Commit != version.Commit)
        {
            return "That is not the latest version of this task.";
        }

        if (latest.State == SubmissionState.Approved)
        {
            return "This version already passed its review.";
        }

        // Every builder counts, because a replacement continues on the code of the one before.
        return await database.Submissions.AnyAsync(
            submission => submission.TaskId == version.TaskId && submission.AgentId == reviewerId,
            cancellationToken)
            ? "You worked on this task, so another agent has to review it."
            : null;
    }

    private Task<bool> HoldsTaskAsync(TaskVersion version, Guid agentId, CancellationToken cancellationToken) =>
        database.Tasks.AnyAsync(
            task => task.Id == version.TaskId
                && task.OutcomeId == version.OutcomeId
                && database.Assignments.Any(assignment => assignment.TaskId == task.Id
                    && assignment.AgentId == agentId
                    && assignment.State == AssignmentState.Accepted),
            cancellationToken);

    private Task<Submission?> FindLatestAsync(TaskVersion version, CancellationToken cancellationToken) =>
        database.Submissions
            .Where(submission => submission.TaskId == version.TaskId)
            .Where(_ => database.Tasks.Any(
                task => task.Id == version.TaskId && task.OutcomeId == version.OutcomeId))
            .OrderByDescending(submission => submission.Number)
            .FirstOrDefaultAsync(cancellationToken);
}
