using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace AssemblyPlatform.Repositories;

/// <param name="Number">Its number.</param>
/// <param name="HtmlUrl">Where people see it.</param>
/// <param name="State">"open" or "closed".</param>
/// <param name="Merged">Null in lists.</param>
/// <param name="MergeableState">"clean" when it can be merged and every check passed. Null in lists.</param>
/// <param name="UpdatedAt">When somebody last pushed to it or wrote something.</param>
/// <param name="Head">What it wants to merge.</param>
/// <param name="Base">Where it goes.</param>
internal sealed record PullRequest(
    int Number,
    string HtmlUrl,
    string State,
    bool? Merged,
    string? MergeableState,
    DateTimeOffset UpdatedAt,
    PullRequestHead Head,
    PullRequestBase Base);

internal sealed record PullRequestHead(string Sha);

internal sealed record PullRequestBase(string Ref, RepositoryDetails Repo)
{
    /// <summary>Assembly opens it that way, but people can point it at another branch.</summary>
    public bool IsDefaultBranch => Ref == Repo.DefaultBranch;
}

internal sealed record RepositoryDetails(string DefaultBranch);

internal sealed record NewPullRequest(string Title, string Body, string Head, string Base);

/// <summary>The only place that talks to GitHub's API.</summary>
internal sealed class GitHub(IOptions<GitHubSettings> settings) : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    private readonly HttpClient client = CreateClient(settings.Value);

    public bool IsConnected => settings.Value.Token is { Length: > 0 };

    /// <summary>
    /// Lets one git command into GitHub. Passed as environment, so that the token is not in the copy of a
    /// repository nor on a command line.
    /// </summary>
    public Dictionary<string, string> AllowGit(string url)
    {
        if (!IsConnected || !GitHubRepository.TryParse(url, out _))
        {
            return [];
        }

        var credentials = Convert.ToBase64String(Encoding.ASCII.GetBytes($"x-access-token:{settings.Value.Token}"));
        return new()
        {
            ["GIT_CONFIG_COUNT"] = "1",
            ["GIT_CONFIG_KEY_0"] = $"http.{GitHubRepository.Host}.extraheader",
            ["GIT_CONFIG_VALUE_0"] = $"Authorization: Basic {credentials}",
        };
    }

    public Task<PullRequest> GetAsync(GitHubRepository repository, int number, CancellationToken cancellationToken) =>
        SendAsync<PullRequest>(HttpMethod.Get, $"repos/{repository}/pulls/{number}", null, cancellationToken);

    /// <summary>Finds the one an interrupted attempt already opened, so there is never a second.</summary>
    public async Task<PullRequest?> FindOpenAsync(
        GitHubRepository repository,
        string branch,
        CancellationToken cancellationToken) =>
        (await SendAsync<List<PullRequest>>(
            HttpMethod.Get,
            $"repos/{repository}/pulls?state=open&head={Uri.EscapeDataString($"{repository.Owner}:{branch}")}",
            null,
            cancellationToken)).FirstOrDefault();

    /// <param name="repository">Where.</param>
    /// <param name="title">Its title.</param>
    /// <param name="body">Its description.</param>
    /// <param name="branch">What to merge into the default branch.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    public async Task<PullRequest> OpenAsync(
        GitHubRepository repository,
        string title,
        string body,
        string branch,
        CancellationToken cancellationToken)
    {
        var details = await SendAsync<RepositoryDetails>(
            HttpMethod.Get, $"repos/{repository}", null, cancellationToken);
        return await SendAsync<PullRequest>(
            HttpMethod.Post,
            $"repos/{repository}/pulls",
            new NewPullRequest(title, body, branch, details.DefaultBranch),
            cancellationToken);
    }

    /// <summary>GitHub itself refuses when anything but this commit is there by now.</summary>
    public Task MergeAsync(
        GitHubRepository repository,
        int number,
        string commit,
        CancellationToken cancellationToken) =>
        SendAsync<JsonElement>(
            HttpMethod.Put, $"repos/{repository}/pulls/{number}/merge", new { sha = commit }, cancellationToken);

    public Task CloseAsync(GitHubRepository repository, int number, CancellationToken cancellationToken) =>
        SendAsync<JsonElement>(
            HttpMethod.Patch, $"repos/{repository}/pulls/{number}", new { state = "closed" }, cancellationToken);

    public void Dispose() => client.Dispose();

    private static HttpClient CreateClient(GitHubSettings settings)
    {
        // Following a redirect would drop the token, and GitHub would then seem to refuse it.
        var handler = new HttpClientHandler { AllowAutoRedirect = false };
        var client = new HttpClient(handler) { BaseAddress = settings.ApiUrl, Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("AssemblyPlatform", null));
        client.DefaultRequestHeaders.Accept.Add(new("application/vnd.github+json"));
        client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        client.DefaultRequestHeaders.Authorization = settings.Token is { Length: > 0 } token
            ? new AuthenticationHeaderValue("Bearer", token)
            : null;
        return client;
    }

    private async Task<T> SendAsync<T>(
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Content = body is null ? null : JsonContent.Create(body, options: Json);
        using var response = await SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return (await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken))!;
        }

        throw new RepositoryException(response.StatusCode switch
        {
            HttpStatusCode.Moved or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect =>
                "This repository moved on GitHub. Change its address in the project.",
            HttpStatusCode.Unauthorized => "GitHub no longer accepts Assembly's token.",
            HttpStatusCode.NotFound => "GitHub does not know this repository, or Assembly's token has no access to it.",
            _ => $"GitHub answered: {await ReadMessageAsync(response, cancellationToken)}",
        });
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await client.SendAsync(request, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException
            || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new RepositoryException("GitHub cannot be reached. Assembly keeps trying.", mayPass: true);
        }
    }

    /// <summary>The message alone is often "Validation Failed". The errors say why.</summary>
    private static async Task<string> ReadMessageAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<GitHubProblem>(Json, cancellationToken);
            var details = problem?.Errors?.Select(error => error.Message ?? $"{error.Field}: {error.Code}") ?? [];
            return string.Join(' ', [problem?.Message ?? $"{(int)response.StatusCode}", .. details]);
        }
        catch (JsonException)
        {
            return $"{(int)response.StatusCode} {response.ReasonPhrase}";
        }
    }

    private sealed record GitHubProblem(string? Message, List<GitHubError>? Errors);

    private sealed record GitHubError(string? Message, string? Field, string? Code);
}
