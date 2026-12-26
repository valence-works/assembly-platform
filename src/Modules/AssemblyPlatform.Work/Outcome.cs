using AssemblyPlatform.Work.Contracts;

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

    /// <summary>What the lead may spend on planning and handing out the work, in dollars.</summary>
    public required decimal PlanningCap { get; set; }

    public OutcomeState State { get; private set; } = OutcomeState.Received;
    public DateTimeOffset StatedAt { get; init; }

    /// <summary>The reviewed version the founder is asked about. Null until there is one.</summary>
    public string? ResultCommit { get; private set; }

    /// <summary>Counts the plans, so that an answer to an earlier one is not taken for this one.</summary>
    public int PlanNumber { get; private set; }

    /// <summary>The one repository this outcome changes. Null until there is a plan.</summary>
    public Guid? RepositoryId { get; private set; }

    /// <summary>What has to be done before this can start. Null when nothing does.</summary>
    public Wait? Wait { get; private set; }

    /// <summary>What keeps this outcome from moving, for the founder to solve. Null when nothing does.</summary>
    public Obstacle? Obstacle { get; set; }

    /// <summary>How far the result is on its way into the repository. Null until it is sent there.</summary>
    public Delivery? Delivery { get; private set; }

    /// <summary>When the result became part of the repository, so that later work builds on it.</summary>
    public DateTimeOffset? MergedAt { get; private set; }

    public bool IsClosed => State is OutcomeState.Accepted or OutcomeState.Rejected;

    /// <summary>Safe to repeat: only a newly received outcome moves.</summary>
    public void HandToLead()
    {
        if (State == OutcomeState.Received)
        {
            State = OutcomeState.WaitingForPlan;
        }
    }

    /// <param name="repositoryId">Where the work happens.</param>
    /// <param name="wait">What has to be done first, or null.</param>
    public void Plan(Guid repositoryId, Wait? wait)
    {
        if (State != OutcomeState.WaitingForPlan)
        {
            throw new InvalidOperationException($"An outcome that is {State} cannot be planned.");
        }

        RepositoryId = repositoryId;
        Wait = wait;
        PlanNumber++;
        State = Rules.StartOfWork == StartOfWork.RightAway ? OutcomeState.InProgress : OutcomeState.PlanProposed;
    }

    /// <summary>Lets the work start although what it waited for is not done.</summary>
    public void StopWaiting() => Wait = null;

    /// <summary>Every task passed its review, so the founder can judge the whole.</summary>
    public void PresentResult(string commit)
    {
        State = OutcomeState.Ready;
        ResultCommit = commit;

        // What stood in the way of an earlier version says nothing about this one.
        Delivery = Delivery is null ? null : Delivery with { Problem = null, MayPass = false };
    }

    /// <summary>
    /// A result that is merged is accepted, also when the founder did so on GitHub without a word here. The
    /// founder may have asked for changes in the meantime. Then the next version still has to get there, also when
    /// that one is ready by now.
    /// </summary>
    public void Deliver(Delivery delivery)
    {
        var isNewest = State is (OutcomeState.Ready or OutcomeState.Accepted) && delivery.Commit == ResultCommit;
        var isWanted = isNewest || State == OutcomeState.Rejected;
        Delivery = isWanted ? delivery : delivery with { State = DeliveryState.Open };
        if (Delivery.State == DeliveryState.Merged)
        {
            MergedAt ??= DateTimeOffset.UtcNow;
            State = IsClosed ? State : OutcomeState.Accepted;
        }
    }

    /// <summary>Whether this decision answers a plan or a result, instead of changing how the work goes.</summary>
    public static bool IsAnswer(DecisionKind kind) =>
        kind is not (DecisionKind.RaiseCap or DecisionKind.TryAgain or DecisionKind.ReplaceAgent
            or DecisionKind.StopWaiting);

    /// <summary>Returns why the founder cannot decide this now, or null when it is done.</summary>
    public string? Decide(Decision decision)
    {
        var aboutPlan = decision.Kind is DecisionKind.ApprovePlan or DecisionKind.ChangePlan;
        if (IsClosed)
        {
            return "This outcome is already closed.";
        }

        if (aboutPlan && (State != OutcomeState.PlanProposed || decision.PlanNumber != PlanNumber))
        {
            return "That plan is not waiting for an answer.";
        }

        if (decision.Kind is DecisionKind.Accept or DecisionKind.AskForChanges
            && (State != OutcomeState.Ready || decision.Commit != ResultCommit))
        {
            return "That version is not waiting for an answer.";
        }

        State = decision.Kind switch
        {
            DecisionKind.ApprovePlan => OutcomeState.InProgress,
            DecisionKind.ChangePlan or DecisionKind.AskForChanges => OutcomeState.WaitingForPlan,
            DecisionKind.Accept => OutcomeState.Accepted,
            DecisionKind.Reject => OutcomeState.Rejected,
            _ => throw new ArgumentOutOfRangeException(nameof(decision), decision.Kind, null),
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
