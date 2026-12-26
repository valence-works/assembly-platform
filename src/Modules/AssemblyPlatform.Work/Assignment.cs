namespace AssemblyPlatform.Work;

/// <summary>
/// One handoff of a task to an agent. The task stays with whoever assigned it until the agent accepts.
/// </summary>
internal sealed class Assignment
{
    public required Guid Id { get; init; }
    public required Guid TaskId { get; init; }
    public required Guid AgentId { get; init; }
    public required Guid AssignedBy { get; init; }
    public AssignmentState State { get; private set; } = AssignmentState.Offered;
    public DateTimeOffset OfferedAt { get; init; }

    public void Accept()
    {
        if (State != AssignmentState.Offered)
        {
            throw new InvalidOperationException($"An assignment that is {State} cannot be accepted.");
        }

        State = AssignmentState.Accepted;
    }

    /// <summary>Takes the task away again, whether or not the agent had accepted it.</summary>
    public void Withdraw() => State = AssignmentState.Withdrawn;
}

internal enum AssignmentState
{
    Offered,
    Accepted,
    Withdrawn,
}
