using System.Net;
using System.Net.Http.Json;
using LinkTracker.Scrapper.Abstractions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace LinkTracker.Tests.IntegrationTests;

public class ScrapperApiTests : IClassFixture<WebApplicationFactory<LinkTracker.Scrapper.Program>>
{
    private readonly HttpClient _client;

    public ScrapperApiTests(WebApplicationFactory<LinkTracker.Scrapper.Program> factory)
    {

        var factoryWithMocks = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {

                var githubClientMock = Substitute.For<IGithubClient>();
                var stackOverflowClientMock = Substitute.For<IStackOverflowClient>();
                var botClientMock = Substitute.For<IBotClient>();
                
                services.AddSingleton(githubClientMock);
                services.AddSingleton(stackOverflowClientMock);
                services.AddSingleton(botClientMock);
            });
        });
        
        _client = factoryWithMocks.CreateClient();
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path, long chatId, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("Tg-Chat-Id", chatId.ToString());
        if (body != null)
        {
            request.Content = JsonContent.Create(body);
        }
        return request;
    }

    [Fact]
    public async Task Test3_1_AddAndGetLink_ShouldReturnOk()
    {
        var chatId = 10L; 
        var uniqueLink = "https://github.com/test/repo1";
        
        await _client.PostAsync($"/tg-chat/{chatId}", null);
        
        var addResponse = await _client.SendAsync(CreateRequest(HttpMethod.Post, "/links", chatId, new { link = uniqueLink }));
        Assert.Equal(HttpStatusCode.OK, addResponse.StatusCode);
        
        var getResponse = await _client.SendAsync(CreateRequest(HttpMethod.Get, "/links", chatId));
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var content = await getResponse.Content.ReadAsStringAsync();
        Assert.Contains(uniqueLink, content);
    }

    [Fact]
    public async Task Test3_2_AddAndDeleteLink_ShouldReturnOk()
    {
        var chatId = 20L;
        await _client.PostAsync($"/tg-chat/{chatId}", null);
        await _client.SendAsync(CreateRequest(HttpMethod.Post, "/links", chatId, new { link = "https://github.com/test/repo2" }));

        var deleteResponse = await _client.SendAsync(CreateRequest(HttpMethod.Delete, "/links", chatId, new { link = "https://github.com/test/repo2" }));
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        var getResponse = await _client.SendAsync(CreateRequest(HttpMethod.Get, "/links", chatId));
        var content = await getResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("https://github.com/test/repo2", content);
    }

    [Fact]
    public async Task Test3_3_DeleteLinkFromWrongChat_ShouldFail()
    {
        var chatId = 30L;
        var wrongChatId = 999L;
        await _client.PostAsync($"/tg-chat/{chatId}", null);
        await _client.SendAsync(CreateRequest(HttpMethod.Post, "/links", chatId, new { link = "https://github.com/test/repo3" }));

        var deleteResponse = await _client.SendAsync(CreateRequest(HttpMethod.Delete, "/links", wrongChatId, new { link = "https://github.com/test/repo3" }));
        Assert.NotEqual(HttpStatusCode.OK, deleteResponse.StatusCode);
    }

    [Fact]
    public async Task Test3_4_AddLinkToNonExistentChat_ShouldFail()
    {
        var nonExistentChatId = 40L;
        var addResponse = await _client.SendAsync(CreateRequest(HttpMethod.Post, "/links", nonExistentChatId, new { link = "https://github.com/test/repo4" }));
        Assert.NotEqual(HttpStatusCode.OK, addResponse.StatusCode);
    }

    [Fact]
    public async Task Test3_5_WorkWithDeletedChat_ShouldFail()
    {
        var chatId = 50L;
        await _client.PostAsync($"/tg-chat/{chatId}", null);
        await _client.DeleteAsync($"/tg-chat/{chatId}");

        var addResponse = await _client.SendAsync(CreateRequest(HttpMethod.Post, "/links", chatId, new { link = "https://github.com/test/repo5" }));
        Assert.NotEqual(HttpStatusCode.OK, addResponse.StatusCode);
    }

    [Fact]
    public async Task Test3_6_DeleteNonExistentChat_ShouldReturnNotFound()
    {
        var nonExistentChatId = 60L;
        var response = await _client.DeleteAsync($"/tg-chat/{nonExistentChatId}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}