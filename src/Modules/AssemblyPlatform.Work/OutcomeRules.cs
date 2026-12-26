namespace AssemblyPlatform.Work;

/// <summary>
/// The founder's choices about how work runs. An outcome keeps the rules it was stated under, so a change
/// never alters work that is already under way.
/// </summary>
internal sealed record OutcomeRules
{
    public const decimal MaximumCap = 10_000;

    public StartOfWork StartOfWork { get; init; } = StartOfWork.AfterApproval;

    /// <summary>What agents may spend on one task, in dollars. Planning an outcome has the same cap.</summary>
    public decimal SpendingCap { get; init; } = 5;

    /// <summary>How far the lead may raise the cap of a task by itself. Null when only the founder may.</summary>
    public decimal? LeadMayRaiseCapTo { get; init; }

    public StuckAgent StuckAgent { get; init; } = StuckAgent.AskFounder;

    public Merging Merging { get; init; } = Merging.ByFounder;

    /// <summary>Returns what is wrong with these rules, or null when they make sense.</summary>
    public string? FindProblem()
    {
        if (SpendingCap is <= 0 or > MaximumCap)
        {
            return $"The spending cap must be more than 0 and at most {MaximumCap}.";
        }

        return LeadMayRaiseCapTo is { } limit && (limit < SpendingCap || limit > MaximumCap)
            ? $"The lead's limit must be at least the spending cap and at most {MaximumCap}."
            : null;
    }
}

internal enum StartOfWork
{
    /// <summary>The founder approves each plan first.</summary>
    AfterApproval,

    /// <summary>Work starts as soon as the lead has planned it.</summary>
    RightAway,
}

/// <summary>What happens when an agent stopped twice without finishing its work.</summary>
internal enum StuckAgent
{
    AskFounder,

    /// <summary>The lead hands the task to an agent again, without asking the founder.</summary>
    LeadReplaces,
}

/// <summary>Who merges a result on GitHub. Agents never do.</summary>
internal enum Merging
{
    ByFounder,

    /// <summary>Assembly does, once the founder accepted the result.</summary>
    OnAcceptance,

    /// <summary>Assembly does, once the result passed its review. The founder is not asked.</summary>
    AfterReview,
}
