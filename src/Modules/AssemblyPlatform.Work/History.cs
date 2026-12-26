using System.Globalization;

namespace AssemblyPlatform.Work;

/// <summary>Adds what happened to the history, to be saved together with the change itself.</summary>
internal sealed class History(WorkDbContext database)
{
    public void AddRequest(Outcome outcome, Guid agentId, AgentAction action, string? refusal)
    {
        database.Add(new HistoryEntry
        {
            ProjectId = outcome.ProjectId,
            OutcomeId = outcome.Id,
            TaskId = action.TaskId,
            Kind = refusal is null ? KindOf(action.Kind) : HistoryKind.ActionRefused,
            AgentId = agentId,
            Text = refusal ?? action.Text,
            Refused = refusal is null ? null : action.Kind,
        });

        // Only the approval of the last open task makes the result ready.
        if (refusal is null && action.Kind == ActionKind.ApproveReview && outcome.State == OutcomeState.Ready)
        {
            AddWithoutAgent(outcome, HistoryKind.ResultReady);
        }
    }

    public void AddDecision(Outcome outcome, Decision decision) =>
        AddWithoutAgent(
            outcome,
            KindOf(decision.Kind),
            decision.Cap is { } cap ? Money(cap) : decision.Words,
            decision.TaskId);

    public static string Money(decimal amount) =>
        string.Create(CultureInfo.InvariantCulture, $"${amount:0.00}");

    /// <summary>For what the founder or Assembly itself did.</summary>
    public void AddWithoutAgent(Outcome outcome, HistoryKind kind, string? text = null, Guid? taskId = null) =>
        database.Add(new HistoryEntry
        {
            ProjectId = outcome.ProjectId,
            OutcomeId = outcome.Id,
            TaskId = taskId,
            Kind = kind,
            AgentId = null,
            Text = text,
            Refused = null,
        });

    public void AddNote(Note note) =>
        database.Add(new HistoryEntry
        {
            ProjectId = note.ProjectId,
            OutcomeId = null,
            TaskId = null,
            Kind = HistoryKind.NoteWritten,
            AgentId = null,
            Text = note.Text,
            Refused = null,
        });

    private static HistoryKind KindOf(ActionKind action) => action switch
    {
        ActionKind.Plan => HistoryKind.PlanProposed,
        ActionKind.Assign => HistoryKind.TaskOffered,
        ActionKind.AcceptAssignment => HistoryKind.TaskAccepted,
        ActionKind.Submit => HistoryKind.VersionSubmitted,
        ActionKind.ReportFinding => HistoryKind.FindingReported,
        ActionKind.ApproveReview => HistoryKind.VersionApproved,
        ActionKind.RaiseCap => HistoryKind.CapRaised,
        ActionKind.AskFounder => HistoryKind.QuestionAsked,
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
    };

    private static HistoryKind KindOf(DecisionKind decision) => decision switch
    {
        DecisionKind.ApprovePlan => HistoryKind.PlanApproved,
        DecisionKind.ChangePlan => HistoryKind.PlanChangeAsked,
        DecisionKind.Accept => HistoryKind.ResultAccepted,
        DecisionKind.AskForChanges => HistoryKind.ChangesAsked,
        DecisionKind.Reject => HistoryKind.Rejected,
        DecisionKind.RaiseCap => HistoryKind.CapRaised,
        DecisionKind.TryAgain => HistoryKind.WorkTriedAgain,
        DecisionKind.ReplaceAgent => HistoryKind.AgentReplaced,
        DecisionKind.StopWaiting => HistoryKind.WaitEnded,
        _ => throw new ArgumentOutOfRangeException(nameof(decision), decision, null),
    };
}
