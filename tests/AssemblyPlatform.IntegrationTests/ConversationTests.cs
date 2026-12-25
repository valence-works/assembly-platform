using System.Net;
using AssemblyPlatform.Work;
using AssemblyPlatform.Work.Contracts;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>What the founder and the agents say to each other, and what is kept of it.</summary>
public sealed class ConversationTests(PlatformFixture platform) : IClassFixture<PlatformFixture>
{
    private static readonly string Commit = new('a', 40);

    [Fact]
    public async Task An_agent_gets_an_answer_to_its_question()
    {
        var team = await TestTeam.CreateAsync(platform, "AskFounder");
        Assert.True((await AskAsync(team, "Which columns?")).Accepted);
        var question = Assert.Single(await team.ListQuestionsAsync());

        var answered = await team.AnswerAsync(question.Id, "Number, date and amount.");
        var repeated = await team.AnswerAsync(question.Id, "Number, date and amount.");
        var changed = await team.AnswerAsync(question.Id, "Only the number.");

        Assert.Equal(HttpStatusCode.NoContent, answered.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, repeated.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.Equal("Number, date and amount.", Assert.Single(await team.ListQuestionsAsync()).Answer);
        Assert.Single(await team.ListHistoryAsync(), entry => entry.Kind == "QuestionAnswered");
    }

    [Fact]
    public async Task An_outcome_has_one_open_question_at_a_time()
    {
        var team = await TestTeam.CreateAsync(platform, "AskFounder");
        await AskAsync(team, "Which columns?");

        var second = await AskAsync(team, "Which separator?");
        await team.AnswerAsync((await team.ListQuestionsAsync())[0].Id, "All of them.");
        var third = await AskAsync(team, "Which separator?");

        Assert.Equal("The founder has not answered the previous question yet.", second.Refusal);
        Assert.True(third.Accepted, third.Refusal);
    }

    [Fact]
    public async Task Another_outcome_cannot_be_used_to_answer_a_question()
    {
        var team = await TestTeam.CreateAsync(platform, "AskFounder");
        await AskAsync(team, "Which columns?");
        var other = await TestTeam.CreateAsync(platform);

        var response = await other.AnswerAsync((await team.ListQuestionsAsync())[0].Id, "None.");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_note_is_kept_once_and_starts_no_work()
    {
        var team = await TestTeam.CreateAsync(platform);
        var id = Guid.NewGuid();

        await team.WriteNoteAsync(id, "Exports are slow on Mondays.");
        var repeated = await team.WriteNoteAsync(id, "Exports are slow on Mondays.");
        var reused = await team.WriteNoteAsync(id, "Something else.");

        Assert.Equal(HttpStatusCode.NoContent, repeated.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);
        Assert.Equal(
            [("OutcomeStated", "Customers can export invoices"), ("NoteWritten", "Exports are slow on Mondays.")],
            (await team.ListConversationAsync()).Select(entry => (entry.Kind, entry.Text)));
        Assert.Equal("WaitingForPlan", (await team.GetOutcomeAsync()).State);
    }

    [Fact]
    public async Task The_history_tells_everything_in_order_and_the_conversation_only_what_concerns_the_founder()
    {
        var work = await TaskInProgress.StartAsync(platform);
        await work.ApproveAsync(Commit);
        await work.SubmitAsync(Commit);
        await work.ApproveAsync(Commit);
        await work.Team.DecideAsync(Guid.NewGuid(), "Accept", commit: Commit);

        var history = await work.Team.ListHistoryAsync();
        var conversation = await work.Team.ListConversationAsync();

        Assert.Equal(
            [
                "OutcomeStated", "PlanProposed", "PlanApproved", "TaskOffered", "TaskAccepted", "ActionRefused",
                "VersionSubmitted", "VersionApproved", "ResultReady", "ResultAccepted",
            ],
            history.Select(entry => entry.Kind));
        Assert.Equal(work.Builder, history.Single(entry => entry.Kind == "VersionSubmitted").AgentId);
        Assert.Equal(
            ["OutcomeStated", "PlanProposed", "PlanApproved", "ResultReady", "ResultAccepted"],
            conversation.Select(entry => entry.Kind));
    }

    [Fact]
    public async Task An_agent_of_another_team_leaves_no_trace_in_the_history()
    {
        var team = await TestTeam.CreateAsync(platform);
        var stranger = await TestTeam.CreateAsync(platform, "AskFounder");

        await team.ActAsync(actions => actions.AskFounderAsync(
            new AgentRequest(Guid.NewGuid(), stranger.Agent), team.Outcome, "May I see this?", default));

        Assert.Equal("OutcomeStated", Assert.Single(await team.ListHistoryAsync()).Kind);
    }

    private static Task<ActionAnswer> AskAsync(TestTeam team, string question) =>
        team.ActAsync(agent => agent.AskFounderAsync(
            new AgentRequest(Guid.NewGuid(), team.Agent), team.Outcome, question, default));
}
