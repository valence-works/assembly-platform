namespace AssemblyPlatform.Work;

/// <summary>What an agent asked for. Stored by name, so renaming one needs a migration.</summary>
internal enum ActionKind
{
    Plan,
    Assign,
    AcceptAssignment,
    Submit,
    ReportFinding,
    ApproveReview,
    AskFounder,
    RaiseCap,
}
