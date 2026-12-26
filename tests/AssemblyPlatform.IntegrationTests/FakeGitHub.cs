using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace AssemblyPlatform.IntegrationTests;

/// <summary>
/// The part of GitHub's API that Assembly uses, on top of real git repositories. Answers have the shape that
/// GitHub documents.
/// </summary>
internal sealed class FakeGitHub(string folder) : IAsyncDisposable
{
    public const string Token = "test-token";

    private readonly List<FakePullRequest> pullRequests = [];
    private readonly Lock gate = new();
    private WebApplication? server;

    public async Task<Uri> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        server = builder.Build();
        server.Urls.Add("http://127.0.0.1:0");
        server.Use((context, next) => context.Request.Headers.Authorization == $"Bearer {Token}"
            ? next(context)
            : RefuseAsync(context));
        server.MapGet("repos/harbor/{name}", () => new { default_branch = "main" });
        server.MapGet("repos/harbor/{name}/pulls", ListAsync);
        server.MapPost("repos/harbor/{name}/pulls", OpenAsync);
        server.MapGet("repos/harbor/{name}/pulls/{number:int}", (string name, int number) => LookAsync(name, number));
        server.MapPatch("repos/harbor/{name}/pulls/{number:int}", (string name, int number) => CloseAsync(Find(name, number)));
        server.MapPut("repos/harbor/{name}/pulls/{number:int}/merge", MergeOverApiAsync);
        await server.StartAsync();
        return new Uri($"{server.Urls.First()}/");
    }

    /// <summary>What pull requests say from now on when they are opened.</summary>
    public string NewState { get; set; } = "clean";

    /// <summary>Opens the next pull request, but fails to say so.</summary>
    public bool LosesNextAnswer { get; set; }

    public int CountFor(string repositoryUrl)
    {
        lock (gate)
        {
            return pullRequests.Count(pull => repositoryUrl.EndsWith(pull.Repository, StringComparison.Ordinal));
        }
    }

    public FakePullRequest Find(string url)
    {
        var parts = new Uri(url).AbsolutePath.Split('/');
        return Find(parts[2], int.Parse(parts[4], CultureInfo.InvariantCulture));
    }

    private FakePullRequest Find(string name, int number)
    {
        lock (gate)
        {
            return pullRequests.Single(pull => pull.Repository == name && pull.Number == number);
        }
    }

    public ValueTask DisposeAsync() => server?.DisposeAsync() ?? ValueTask.CompletedTask;

    /// <summary>Does what the button on GitHub does.</summary>
    public async Task MergeAsync(FakePullRequest pull)
    {
        await TestGit.RunAsync(PathOf(pull), "update-ref", $"refs/heads/{pull.Base}", $"refs/heads/{pull.Branch}");
        pull.State = "closed";
        pull.IsMerged = true;
    }

    /// <summary>Renames the repository of a pull request, and returns its new address.</summary>
    public string Rename(FakePullRequest pull)
    {
        var name = $"{pull.Repository}-renamed";
        Directory.Move(PathOf(pull), Path.Combine(folder, name));
        pull.Repository = name;
        return $"https://github.com/harbor/{name}";
    }

    /// <summary>Does what somebody does who pushes to the branch.</summary>
    public async Task AddCommitAsync(FakePullRequest pull)
    {
        var branch = $"refs/heads/{pull.Branch}";
        var commit = await TestGit.RunAsync(
            PathOf(pull),
            "-c", "user.name=Test", "-c", "user.email=test@example.invalid",
            "commit-tree", $"{branch}^{{tree}}", "-p", branch, "-m", "Added on GitHub");
        await TestGit.RunAsync(PathOf(pull), "update-ref", branch, commit);
    }

    private async Task<object> LookAsync(string name, int number)
    {
        var pull = Find(name, number);
        pull.Looks++;
        await (pull.WhileLooking?.Invoke() ?? Task.CompletedTask);
        return await DescribeAsync(pull);
    }

    private static Task RefuseAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return context.Response.WriteAsJsonAsync(new { message = "Bad credentials" }, context.RequestAborted);
    }

    private async Task<IResult> ListAsync(string name, string head, string state)
    {
        List<FakePullRequest> found;
        lock (gate)
        {
            found = pullRequests.FindAll(
                pull => pull.Repository == name && $"harbor:{pull.Branch}" == head && pull.State == state);
        }

        return Results.Json(await Task.WhenAll(found.Select(DescribeAsync)));
    }

    private async Task<IResult> OpenAsync(string name, OpenRequest request)
    {
        FakePullRequest pull;
        lock (gate)
        {
            pull = new(name, pullRequests.Count(pull => pull.Repository == name) + 1, request.Title, request.Head) { MergeableState = NewState };
            pullRequests.Add(pull);
        }

        if (LosesNextAnswer)
        {
            LosesNextAnswer = false;
            return Results.StatusCode(StatusCodes.Status502BadGateway);
        }

        return Results.Json(await DescribeAsync(pull), statusCode: StatusCodes.Status201Created);
    }

    private Task<object> CloseAsync(FakePullRequest pull)
    {
        pull.State = "closed";
        return DescribeAsync(pull);
    }

    private async Task<IResult> MergeOverApiAsync(string name, int number, MergeRequest request)
    {
        var pull = Find(name, number);
        if (request.Sha != await FindHeadAsync(pull))
        {
            return Results.Json(new { message = "Head branch was modified." }, statusCode: StatusCodes.Status409Conflict);
        }

        await MergeAsync(pull);
        return Results.Json(new { merged = true });
    }

    private async Task<object> DescribeAsync(FakePullRequest pull) => new
    {
        number = pull.Number,
        html_url = $"https://github.com/harbor/{pull.Repository}/pull/{pull.Number}",
        state = pull.State,
        merged = pull.IsMerged,
        mergeable_state = pull.MergeableState,
        updated_at = pull.UpdatedAt,
        head = new { sha = await FindHeadAsync(pull) },
        @base = new { @ref = pull.Base, repo = new { default_branch = "main" } },
    };

    private Task<string> FindHeadAsync(FakePullRequest pull) =>
        TestGit.RunAsync(PathOf(pull), "rev-parse", $"refs/heads/{pull.Branch}");

    private string PathOf(FakePullRequest pull) => Path.Combine(folder, pull.Repository);

    private sealed record OpenRequest(string Title, string Head);

    private sealed record MergeRequest(string Sha);
}

internal sealed class FakePullRequest(string repository, int number, string title, string branch)
{
    public string Repository { get; set; } = repository;
    public int Number => number;
    public string Title => title;
    public string Branch => branch;
    public string State { get; set; } = "open";

    /// <summary>The branch it goes to. People can change that on GitHub.</summary>
    public string Base { get; set; } = "main";
    public required string MergeableState { get; set; }

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>How often Assembly looked at it.</summary>
    public int Looks { get; set; }

    /// <summary>What happens elsewhere before Assembly gets its answer.</summary>
    public Func<Task>? WhileLooking { get; set; }

    public bool IsMerged { get; set; }
}
