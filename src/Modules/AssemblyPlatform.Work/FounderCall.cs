namespace AssemblyPlatform.Work;

/// <summary>What only the founder can do for an outcome now. Not stored.</summary>
internal enum FounderCall
{
    AnswerQuestion,
    JudgePlan,
    JudgeResult,
    SolveObstacle,

    /// <summary>The result is accepted, and the founder's rules leave merging to the founder.</summary>
    MergeResult,

    /// <summary>The result cannot get into the repository by itself.</summary>
    SolveDelivery,
}

internal static class FounderCalls
{
    /// <summary>Returns null when the outcome goes on, or ended, without the founder.</summary>
    public static FounderCall? Find(Outcome outcome, bool hasOpenQuestion)
    {
        if (hasOpenQuestion && !outcome.IsClosed)
        {
            return FounderCall.AnswerQuestion;
        }

        if (outcome.Obstacle is not null)
        {
            return FounderCall.SolveObstacle;
        }

        return outcome.State switch
        {
            OutcomeState.PlanProposed => FounderCall.JudgePlan,
            OutcomeState.Ready => FindForResult(outcome),
            OutcomeState.Accepted when outcome.MergedAt is null => FindForMerging(outcome),
            _ => null,
        };
    }

    private static FounderCall? FindForResult(Outcome outcome)
    {
        // Assembly merges this one without asking, unless there is nothing it could merge with.
        var mergesItself = outcome.Rules.Merging == Merging.AfterReview
            && outcome.Delivery is not { Commit: not null, PullRequestNumber: null };
        return mergesItself ? FindForMerging(outcome) : FounderCall.JudgeResult;
    }

    private static FounderCall? FindForMerging(Outcome outcome)
    {
        if (outcome.Delivery is { Problem: not null, MayPass: false })
        {
            return FounderCall.SolveDelivery;
        }

        return outcome.Rules.Merging == Merging.ByFounder || outcome.Delivery is { Commit: not null, PullRequestNumber: null }
            ? FounderCall.MergeResult
            : null;
    }
}
