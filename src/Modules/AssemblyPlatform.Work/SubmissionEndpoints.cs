using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal sealed record SubmissionResponse(
    Guid Id,
    int Number,
    Guid AgentId,
    string Commit,
    string Summary,
    SubmissionState State,
    DateTimeOffset SubmittedAt,
    ApprovalResponse? Approval,
    IReadOnlyList<FindingResponse> Findings);

internal sealed record ApprovalResponse(Guid AgentId, string Text, DateTimeOffset ApprovedAt);

internal sealed record FindingResponse(Guid Id, Guid AgentId, string Text, DateTimeOffset ReportedAt);

internal static class SubmissionEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints
            .MapGet(
                "api/organizations/{organizationId:guid}/outcomes/{outcomeId:guid}/tasks/{taskId:guid}/submissions",
                ListAsync)
            .WithTags("Work")
            .WithName("listSubmissions");

    private static async Task<Ok<List<SubmissionResponse>>> ListAsync(
        [AsParameters] TaskAddress address,
        [FromServices] WorkDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await database.Submissions
            .Where(submission => submission.TaskId == address.TaskId)
            .Where(_ => database.Tasks.Any(
                task => task.Id == address.TaskId && task.OutcomeId == address.OutcomeId))
            .Where(_ => database.Outcomes.Any(
                outcome => outcome.Id == address.OutcomeId && outcome.OrganizationId == address.OrganizationId))
            .OrderBy(submission => submission.Number)
            .Select(submission => new SubmissionResponse(
                submission.Id,
                submission.Number,
                submission.AgentId,
                submission.Commit,
                submission.Summary,
                submission.State,
                submission.SubmittedAt,
                submission.ApprovedBy == null
                    ? null
                    : new ApprovalResponse(
                        submission.ApprovedBy.Value, submission.Approval!, submission.ApprovedAt!.Value),
                database.Findings
                    .Where(finding => finding.SubmissionId == submission.Id)
                    .OrderBy(finding => finding.ReportedAt)
                    .Select(finding => new FindingResponse(
                        finding.Id, finding.ReportedBy, finding.Text, finding.ReportedAt))
                    .ToList()))
            .ToListAsync(cancellationToken));
}

internal sealed record TaskAddress(Guid OrganizationId, Guid OutcomeId, Guid TaskId);
