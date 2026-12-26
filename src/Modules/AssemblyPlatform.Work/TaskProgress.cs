namespace AssemblyPlatform.Work;

/// <summary>A task, who has it, and how its newest version is doing.</summary>
internal sealed record TaskProgress(
    Guid OutcomeId,
    Guid Id,
    string Title,
    Guid? AgentId,
    int Versions,
    SubmissionState? Newest)
{
    /// <summary>
    /// Finds the task that is being worked on. There is one at a time, because each builds on the code of the one
    /// before.
    /// </summary>
    /// <param name="tasks">All tasks of one outcome, in order.</param>
    public static TaskProgress? FindCurrent(IEnumerable<TaskProgress> tasks) =>
        tasks.FirstOrDefault(task => task.Newest != SubmissionState.Approved);

    /// <summary>Says where this task is.</summary>
    /// <param name="outcome">Its outcome.</param>
    /// <param name="tasks">All tasks of that outcome, in order.</param>
    public TaskState FindState(Outcome outcome, IEnumerable<TaskProgress> tasks)
    {
        if (Newest == SubmissionState.Approved)
        {
            return TaskState.Passed;
        }

        if (outcome.IsClosed)
        {
            return TaskState.Stopped;
        }

        if (AgentId is null || FindCurrent(tasks) != this)
        {
            return TaskState.Waiting;
        }

        return Newest switch
        {
            SubmissionState.InReview => TaskState.InReview,
            SubmissionState.SentBack => TaskState.BeingFixed,
            _ => TaskState.Building,
        };
    }
}

/// <summary>Where a task is, for the founder to read. Not stored.</summary>
internal enum TaskState
{
    Waiting,
    Building,
    InReview,
    BeingFixed,
    Passed,

    /// <summary>The founder closed the outcome first.</summary>
    Stopped,
}
