namespace AssemblyPlatform.Work;

/// <summary>One version of a task's result. It is judged by an agent that did not build any version of it.</summary>
internal sealed class Submission
{
    public const int MaximumSummaryLength = 4000;
    public const int MaximumApprovalLength = 20_000;

    /// <summary>The length of a full commit hash. A shortened one could come to mean another commit.</summary>
    public const int CommitLength = 40;

    public required Guid Id { get; init; }
    public required Guid TaskId { get; init; }
    public required Guid AgentId { get; init; }

    /// <summary>Counts the versions of one task, starting at 1.</summary>
    public required int Number { get; init; }

    public required string Commit { get; init; }
    public required string Summary { get; init; }
    public DateTimeOffset SubmittedAt { get; init; }

    public SubmissionState State { get; private set; } = SubmissionState.InReview;
    public Guid? ApprovedBy { get; private set; }
    public string? Approval { get; private set; }
    public DateTimeOffset? ApprovedAt { get; private set; }

    /// <summary>Stays sent back when the reviewer reports a second finding.</summary>
    public void SendBack()
    {
        RequireNotApproved();
        State = SubmissionState.SentBack;
    }

    public void Approve(Guid reviewerId, string approval)
    {
        RequireNotApproved();
        State = SubmissionState.Approved;
        ApprovedBy = reviewerId;
        Approval = approval;
        ApprovedAt = DateTimeOffset.UtcNow;
    }

    private void RequireNotApproved()
    {
        if (State == SubmissionState.Approved)
        {
            throw new InvalidOperationException("An approved submission does not change.");
        }
    }
}

internal enum SubmissionState
{
    InReview,
    SentBack,
    Approved,
}
