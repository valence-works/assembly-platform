namespace AssemblyPlatform.IntegrationTests;

// What the API answers, as far as tests look at it.
internal sealed record AgentView(Guid Id, string? Program);

internal sealed record OutcomeView(
    Guid Id,
    string State,
    int PlanNumber,
    string? ResultCommit,
    ObstacleView? Obstacle,
    WaitView? Wait,
    Guid? RepositoryId,
    DeliveryView? Delivery)
{
    public string? NeedsYou { get; init; }
    public QuestionView? Question { get; init; }
    public List<TaskSummaryView> Tasks { get; init; } = [];
}

internal sealed record TaskSummaryView(Guid Id, string Title, string State, Guid? AgentId);

internal sealed record DeliveryView(string Branch, string? Commit, string? PullRequestUrl, string State, string? Problem);

internal sealed record WaitView(Guid OutcomeId, string Reason);

internal sealed record ObstacleView(string Kind, Guid? TaskId, string Text);

internal sealed record DecisionView(string Kind, string? Words, string? Commit);

internal sealed record QuestionView(Guid Id, Guid AgentId, string Text, string? Answer);

internal sealed record HistoryView(string Kind, Guid? AgentId, string? Text);

internal sealed record SessionView(Guid Id, Guid AgentId, string Purpose, Guid? TaskId, string State, string? Problem);

internal sealed record TaskView(
    Guid Id,
    string Title,
    string Check,
    decimal Cap,
    decimal Spent,
    AssignmentView? Assignment);

internal sealed record AssignmentView(Guid AgentId, string State);

internal sealed record RequestView(Guid AgentId, string Action, string? Refusal);

internal sealed record SubmissionView(
    int Number,
    string Commit,
    string State,
    ApprovalView? Approval,
    List<FindingView> Findings);

internal sealed record ApprovalView(Guid AgentId, string Text);

internal sealed record FindingView(Guid AgentId, string Text);
