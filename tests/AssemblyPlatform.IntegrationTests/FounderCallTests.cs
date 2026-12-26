using AssemblyPlatform.Work;
using AssemblyPlatform.Work.Contracts;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>Who has to do something about a reviewed result, for each way of merging.</summary>
public sealed class FounderCallTests
{
    private static readonly string Commit = new('a', 40);

    private static readonly Delivery Pushed = new("assembly/1", Commit, null, null, DeliveryState.Open, null);
    private static readonly Delivery Offered = Pushed with { PullRequestNumber = 1 };
    private static readonly Delivery Checking = Offered with { Problem = "A check runs.", MayPass = true };
    private static readonly Delivery Blocked = Offered with { Problem = "It conflicts." };

    public static TheoryData<string, bool, string, string?> Results => new()
    {
        // Who merges, whether the founder accepted, how far the result is, and what the founder has to do.
        { "ByFounder", false, "nothing", "JudgeResult" },
        { "ByFounder", false, "offered", "JudgeResult" },
        { "ByFounder", true, "nothing", null },
        { "ByFounder", true, "offered", "MergeResult" },
        { "ByFounder", true, "blocked", "SolveDelivery" },
        { "OnAcceptance", false, "offered", "JudgeResult" },
        { "OnAcceptance", true, "offered", null },
        { "OnAcceptance", true, "checking", null },
        { "OnAcceptance", true, "blocked", "SolveDelivery" },
        { "OnAcceptance", true, "pushed", "MergeResult" },
        { "AfterReview", false, "nothing", null },
        { "AfterReview", false, "checking", null },
        { "AfterReview", false, "blocked", "SolveDelivery" },
        { "AfterReview", false, "pushed", "JudgeResult" },
    };

    [Theory]
    [MemberData(nameof(Results))]
    public void The_founder_is_called_only_when_nobody_else_can_go_on(
        string merging,
        bool isAccepted,
        string delivery,
        string? expected)
    {
        var outcome = CreateReady(Enum.Parse<Merging>(merging));
        if (isAccepted)
        {
            Assert.Null(outcome.Decide(Decide(outcome, DecisionKind.Accept)));
        }

        if (FindDelivery(delivery) is { } known)
        {
            outcome.Deliver(known);
        }

        Assert.Equal(expected, FounderCalls.Find(outcome, hasOpenQuestion: false)?.ToString());
    }

    [Theory]
    [InlineData("ByFounder", "nothing", true)]
    [InlineData("OnAcceptance", "nothing", false)]
    [InlineData("OnAcceptance", "offered", false)]
    [InlineData("OnAcceptance", "pushed", true)]
    public void The_founder_knows_who_merges_before_accepting(string merging, string delivery, bool expected)
    {
        var outcome = CreateReady(Enum.Parse<Merging>(merging));
        if (FindDelivery(delivery) is { } known)
        {
            outcome.Deliver(known);
        }

        Assert.Equal(expected, FounderCalls.IsMergedByFounder(outcome));
    }

    [Fact]
    public void Nothing_is_asked_about_an_outcome_that_was_rejected()
    {
        var outcome = CreateReady(Merging.ByFounder);

        outcome.Decide(Decide(outcome, DecisionKind.Reject));

        Assert.Null(FounderCalls.Find(outcome, hasOpenQuestion: true));
    }

    private static Outcome CreateReady(Merging merging)
    {
        var outcome = new Outcome
        {
            Id = Guid.NewGuid(),
            OrganizationId = Guid.NewGuid(),
            ProjectId = Guid.NewGuid(),
            Statement = "Customers can export invoices",
            Rules = new OutcomeRules { Merging = merging },
            PlanningCap = 5,
        };
        outcome.PresentResult(Commit);
        return outcome;
    }

    private static Decision Decide(Outcome outcome, DecisionKind kind) =>
        new()
        {
            Id = Guid.NewGuid(),
            OutcomeId = outcome.Id,
            Kind = kind,
            Words = null,
            PlanNumber = null,
            Commit = Commit,
            TaskId = null,
            Cap = null,
        };

    private static Delivery? FindDelivery(string name) => name switch
    {
        "pushed" => Pushed,
        "offered" => Offered,
        "checking" => Checking,
        "blocked" => Blocked,
        _ => null,
    };
}
