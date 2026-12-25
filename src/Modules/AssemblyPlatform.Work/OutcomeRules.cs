namespace AssemblyPlatform.Work;

/// <summary>
/// The founder's choices about how work runs. An outcome keeps the rules it was stated under, so a change
/// never alters work that is already under way.
/// </summary>
internal sealed record OutcomeRules
{
    public StartOfWork StartOfWork { get; init; } = StartOfWork.AfterApproval;
}

internal enum StartOfWork
{
    /// <summary>The founder approves each plan first.</summary>
    AfterApproval,

    /// <summary>Work starts as soon as the lead has planned it.</summary>
    RightAway,
}
