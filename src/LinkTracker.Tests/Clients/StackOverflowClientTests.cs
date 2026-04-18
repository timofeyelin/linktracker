using System.Net;
using LinkTracker.Scrapper.Clients;
using Microsoft.Extensions.Logging.Abstractions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace LinkTracker.Tests.Clients;

public class StackOverflowClientTests : IDisposable
{
    private readonly StackOverflowClient _client;
    private readonly WireMockServer _server;

    public StackOverflowClientTests()
    {
        _server = WireMockServer.Start();

        var httpClient = new HttpClient { BaseAddress = new Uri(_server.Url!) };

        _client = new StackOverflowClient(httpClient, NullLogger<StackOverflowClient>.Instance);
    }

    public void Dispose()
    {
        _server.Stop();
        _server.Dispose();
    }

    [Fact]
    public async Task GetAnswersAsync_ValidUrl_ReturnsDeserializedAnswers()
    {
        var questionId = 12345;
        var url = $"https://stackoverflow.com/questions/{questionId}/sample-question";
        var since = DateTimeOffset.UtcNow.AddDays(-1);
        var expectedUnixTime = since.ToUnixTimeSeconds();


        var jsonResponse = """
                           {
                               "items": [
                                   {
                                       "answer_id": 987654,
                                       "creation_date": 1672531200,
                                       "body_markdown": "Test answer body",
                                       "owner": { "display_name": "TimTim" }
                                   }
                               ]
                           }
                           """;

        _server
            .Given(Request.Create()
                .WithPath($"/2.3/questions/{questionId}/answers")
                .UsingGet()
                .WithParam("site", "stackoverflow")
                .WithParam("filter", "withbody")
                .WithParam("fromdate", expectedUnixTime.ToString()))
            .RespondWith(Response.Create()
                .WithStatusCode(HttpStatusCode.OK)
                .WithHeader("Content-Type", "application/json")
                .WithBody(jsonResponse));

        var result = await _client.GetAnswersAsync(url, since, CancellationToken.None);


        Assert.NotNull(result);
        Assert.Single(result);
        Assert.Equal(987654, result[0].AnswerId);
        Assert.Equal("Test answer body", result[0].BodyMarkdown);
        Assert.Equal("TimTim", result[0].Owner?.DisplayName);
    }

    [Fact]
    public async Task GetAnswersAsync_ApiReturns404NotFound_ReturnsEmptyList()
    {
        var url = "https://stackoverflow.com/questions/9999999/deleted-question";

        _server
            .Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(HttpStatusCode.NotFound));


        var result = await _client.GetAnswersAsync(url, null, CancellationToken.None);


        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Fact]
    public async Task GetAnswersAsync_ApiReturns502BadGateway_ThrowsHttpRequestException()
    {
        var url = "https://stackoverflow.com/questions/1111/test";

        _server
            .Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(HttpStatusCode.BadGateway));

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            _client.GetAnswersAsync(url, null, CancellationToken.None));
    }

    [Fact]
    public async Task GetAnswersAsync_InvalidUrlFormat_ReturnsEmptyListWithoutHttpRequest()
    {
        var invalidUrl = "not-a-url";

        var result = await _client.GetAnswersAsync(invalidUrl, null, CancellationToken.None);

        Assert.Empty(result);
        Assert.Empty(_server.LogEntries);
    }
}