using System.Net;
using LinkTracker.Scrapper.Clients;
using Microsoft.Extensions.Logging.Abstractions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace LinkTracker.Tests.Clients;

public class GithubClientTests : IDisposable
{
    private readonly GithubClient _client;
    private readonly WireMockServer _server;

    public GithubClientTests()
    {
        _server = WireMockServer.Start();
        var httpClient = new HttpClient { BaseAddress = new Uri(_server.Url!) };

        httpClient.DefaultRequestHeaders.Add("User-Agent", "LinkTracker-Tests");

        _client = new GithubClient(httpClient, NullLogger<GithubClient>.Instance);
    }

    public void Dispose()
    {
        _server.Stop();
        _server.Dispose();
    }

    [Fact]
    public async Task GetIssuesAsync_ValidUrl_ReturnsDeserializedIssues()
    {
        var owner = "test-owner";
        var repo = "test-repo";
        var url = $"https://github.com/{owner}/{repo}";
        var since = DateTimeOffset.UtcNow.AddDays(-1);

        var jsonResponse = """
                           [
                               {
                                   "id": 100500,
                                   "title": "Fix critical bug",
                                   "state": "open",
                                   "created_at": "2026-04-16T12:00:00Z",
                                   "html_url": "https://github.com/test-owner/test-repo/issues/100500",
                                   "user": { "login": "Tim" }
                               }
                           ]
                           """;

        _server.Given(Request.Create().WithPath($"/repos/{owner}/{repo}/issues").UsingGet().WithParam("state", "all").WithParam("since", since.ToString("o"))).RespondWith(Response.Create().WithStatusCode(HttpStatusCode.OK).WithHeader("Content-Type", "application/json").WithBody(jsonResponse));

        var result = await _client.GetIssuesAsync(url, since, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Single(result);
        Assert.Equal("Fix critical bug", result[0].Title);
        Assert.Equal("Tim", result[0].User?.Login);
    }

    [Fact]
    public async Task GetIssuesAsync_RateLimitExceeded_ThrowsHttpRequestException()
    {
        var url = "https://github.com/owner/repo";

        _server.Given(Request.Create().UsingGet()).RespondWith(Response.Create().WithStatusCode(HttpStatusCode.Forbidden).WithHeader("X-RateLimit-Remaining", "0"));

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => _client.GetIssuesAsync(url, null, CancellationToken.None));

        Assert.Contains("403", ex.Message);
    }
}