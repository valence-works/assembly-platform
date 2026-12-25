using AssemblyPlatform.Work;
using AssemblyPlatform.Work.Contracts;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>A planned task that a builder has accepted, with a reviewer ready to judge it.</summary>
internal sealed record TaskInProgress(TestTeam Team, Guid Task, Guid Builder, Guid Reviewer)
{
    /// <param name="platform">The running application.</param>
    /// <param name="builderPermissions">What the builder's role may do. Only submitting when left out.</param>
    public static async Task<TaskInProgress> StartAsync(PlatformFixture platform, params string[] builderPermissions)
    {
        var team = await TestTeam.CreateAsync(platform, "Plan", "Assign");
        var (_, builder) = await team.AddAgentAsync(builderPermissions is [] ? ["Submit"] : builderPermissions);
        var (_, reviewer) = await team.AddAgentAsync("ReportFinding", "ApproveReview");
        var task = await team.StartOneTaskAsync();
        var work = new TaskInProgress(team, task, builder, reviewer);
        var answer = await work.TakeAsync();
        Assert.True(answer.Accepted, answer.Refusal);
        return work;
    }

    /// <summary>The lead offers the task to the builder, who accepts it.</summary>
    public async Task<ActionAnswer> TakeAsync()
    {
        await Team.ActAsync(lead => lead.AssignAsync(NewRequest(Team.Agent), Team.Outcome, Task, Builder, default));
        return await Team.ActAsync(actions =>
            actions.AcceptAssignmentAsync(NewRequest(Builder), Team.Outcome, Task, default));
    }

    public Task<ActionAnswer> SubmitAsync(string commit) =>
        Team.ActAsync(builder =>
            builder.SubmitAsync(NewRequest(Builder), Version(commit), "Streams the file.", default));

    public Task<ActionAnswer> ReportFindingAsync(string commit, string finding) =>
        Team.ActAsync(reviewer =>
            reviewer.ReportFindingAsync(NewRequest(Reviewer), Version(commit), finding, default));

    public Task<ActionAnswer> ApproveAsync(string commit) =>
        Team.ActAsync(reviewer =>
            reviewer.ApproveReviewAsync(NewRequest(Reviewer), Version(commit), "I ran every test.", default));

    public Task<List<SubmissionView>> ListSubmissionsAsync() => Team.ListSubmissionsAsync(Task);

    private TaskVersion Version(string commit) => new(Team.Outcome, Task, commit);

    private static AgentRequest NewRequest(Guid agent) => new(Guid.NewGuid(), agent);
}
