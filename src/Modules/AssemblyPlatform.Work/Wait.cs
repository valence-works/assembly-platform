namespace AssemblyPlatform.Work;

/// <summary>Why an outcome does not start before another one is done.</summary>
internal sealed record Wait(Guid OutcomeId, string Reason)
{
    public const int MaximumReasonLength = 500;
}
