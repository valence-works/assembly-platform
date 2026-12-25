namespace AssemblyPlatform.Work;

/// <summary>What the founder asked an organization to achieve, in the founder's own words.</summary>
internal sealed class Outcome
{
    public const int MaximumStatementLength = 4000;

    public required Guid Id { get; init; }
    public required Guid OrganizationId { get; init; }
    public required Guid ProjectId { get; init; }
    public required string Statement { get; init; }
    public OutcomeState State { get; private set; } = OutcomeState.Received;
    public DateTimeOffset StatedAt { get; init; }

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

        State = OutcomeState.Planned;
        return true;
    }
}

internal enum OutcomeState
{
    Received,
    WaitingForPlan,
    Planned,
}
