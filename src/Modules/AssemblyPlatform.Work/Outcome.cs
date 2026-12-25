namespace AssemblyPlatform.Work;

/// <summary>What the founder asked an organization to achieve, in the founder's own words.</summary>
internal sealed class Outcome
{
    public const int MaximumStatementLength = 4000;

    public required Guid Id { get; init; }
    public required Guid OrganizationId { get; init; }
    public required Guid ProjectId { get; init; }
    public required string Statement { get; init; }
    public required OutcomeRules Rules { get; init; }
    public OutcomeState State { get; private set; } = OutcomeState.Received;
    public DateTimeOffset StatedAt { get; init; }

    /// <summary>The reviewed version the founder is asked about. Null until there is one.</summary>
    public string? ResultCommit { get; private set; }

    public bool IsClosed => State is OutcomeState.Accepted or OutcomeState.Rejected;

    /// <summary>Safe to repeat: only a newly received outcome moves.</summary>
    public void HandToLead()
    {
        if (State == OutcomeState.Received)
        {
            State = OutcomeState.WaitingForPlan;
        }
    }

    /// <summary>Returns false when the outcome is not waiting for a plan.</summary>
    public bool TryPlan()
    {
        if (State != OutcomeState.WaitingForPlan)
        {
            return false;
        }

        State = Rules.StartOfWork == StartOfWork.RightAway ? OutcomeState.InProgress : OutcomeState.PlanProposed;
        return true;
    }

    /// <summary>Every task passed its review, so the founder can judge the whole.</summary>
    public void PresentResult(string commit)
    {
        State = OutcomeState.Ready;
        ResultCommit = commit;
    }

    /// <summary>Returns why the founder cannot decide this now, or null when it is done.</summary>
    public string? Decide(DecisionKind kind, string? commit)
    {
        var aboutPlan = kind is DecisionKind.ApprovePlan or DecisionKind.ChangePlan;
        if (IsClosed)
        {
            return "This outcome is already closed.";
        }

        if (aboutPlan && State != OutcomeState.PlanProposed)
        {
            return "There is no plan waiting for an answer.";
        }

        if (kind is DecisionKind.Accept or DecisionKind.AskForChanges
            && (State != OutcomeState.Ready || commit != ResultCommit))
        {
            return "That version is not waiting for an answer.";
        }

        State = kind switch
        {
            DecisionKind.ApprovePlan => OutcomeState.InProgress,
            DecisionKind.ChangePlan or DecisionKind.AskForChanges => OutcomeState.WaitingForPlan,
            DecisionKind.Accept => OutcomeState.Accepted,
            DecisionKind.Reject => OutcomeState.Rejected,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };
        return null;
    }
}

/// <summary>Stored by name, so renaming one needs a migration.</summary>
internal enum OutcomeState
{
    Received,
    WaitingForPlan,
    PlanProposed,
    InProgress,
    Ready,
    Accepted,
    Rejected,
}
