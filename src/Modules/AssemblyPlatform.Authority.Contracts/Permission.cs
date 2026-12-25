namespace AssemblyPlatform.Authority.Contracts;

/// <summary>The only things an agent can ever ask Assembly to do.</summary>
public enum Permission
{
    Plan,
    Assign,
    Submit,
    ReportFinding,
    ApproveReview,
    AskFounder,
}
