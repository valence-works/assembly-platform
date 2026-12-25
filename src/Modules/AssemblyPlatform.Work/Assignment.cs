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

    public void Accept() => AnswerOffer(AssignmentState.Accepted);

    public void Withdraw() => AnswerOffer(AssignmentState.Withdrawn);

    private void AnswerOffer(AssignmentState answer)
    {
        if (State != AssignmentState.Offered)
        {
            throw new InvalidOperationException($"An assignment that is {State} cannot become {answer}.");
        }

        State = answer;
    }
}

internal enum AssignmentState
{
    Offered,
    Accepted,
    Withdrawn,
}
