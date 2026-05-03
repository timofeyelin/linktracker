using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace LinkTracker.Tests.IntegrationTests;

[Trait("Category", "Integration")]
[Collection("Valkey")]
public class ValkeyCacheApiTests(ScrapperValkeyTestFactory factory)
{
    private static void ConfigureExternalClients(IServiceCollection services)
    {
        services.AddSingleton(Substitute.For<IGithubClient>());
        services.AddSingleton(Substitute.For<IStackOverflowClient>());
        services.AddSingleton(Substitute.For<IBotClient>());
    }

    private static HttpRequestMessage CreateLinksRequest(
        HttpMethod method,
        string path,
        long chatId,
        object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("Tg-Chat-Id", chatId.ToString());

        if (body != null)
        {
            request.Content = JsonContent.Create(body);
        }

        return request;
    }

    private static async Task RegisterChatAsync(HttpClient client, long chatId)
    {
        var response = await client.PostAsync($"/tg-chat/{chatId}", null);
        response.EnsureSuccessStatusCode();
    }

    private static async Task AddLinkAsync(HttpClient client, long chatId, string link)
    {
        var response = await client.SendAsync(
            CreateLinksRequest(HttpMethod.Post, "/links", chatId, new { link }));

        response.EnsureSuccessStatusCode();
    }

    private static async Task RemoveLinkAsync(HttpClient client, long chatId, string link)
    {
        var response = await client.SendAsync(
            CreateLinksRequest(HttpMethod.Delete, "/links", chatId, new { link }));

        response.EnsureSuccessStatusCode();
    }

    private static async Task<ListLinksResponse> GetLinksAsync(HttpClient client, long chatId)
    {
        var response = await client.SendAsync(
            CreateLinksRequest(HttpMethod.Get, "/links", chatId));

        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<ListLinksResponse>();

        Assert.NotNull(body);

        return body;
    }
    
    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task GetLinks_ShouldCacheResponseAsExpectedJsonInValkey(string accessType)
    {
        await using var appFactory = factory.CreateFactoryWithAccessType(
            accessType,
            ConfigureExternalClients);

        var client = appFactory.CreateClient();

        var chatId = TestChatIds.Next();
        var link = $"https://github.com/test/repo_{Guid.NewGuid():N}";

        await RegisterChatAsync(client, chatId);
        await AddLinkAsync(client, chatId, link);

        var response = await GetLinksAsync(client, chatId);

        Assert.Equal(1, response.Size);
        Assert.Contains(response.Links, item => item.Url.ToString() == link);

        var cachedJson = await factory.GetRawCacheValueAsync(chatId);

        Assert.False(string.IsNullOrWhiteSpace(cachedJson));

        using var document = JsonDocument.Parse(cachedJson!);
        var root = document.RootElement;

        Assert.True(root.TryGetProperty("links", out var links));
        Assert.True(root.TryGetProperty("size", out var size));

        Assert.Equal(1, size.GetInt32());
        Assert.Equal(1, links.GetArrayLength());

        var cachedLink = links[0];

        Assert.True(cachedLink.TryGetProperty("url", out var cachedUrl));
        Assert.Equal(link, cachedUrl.GetString());
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task GetLinks_WhenCacheAlreadyContainsValue_ShouldReturnCachedResponse(string accessType)
    {
        await using var appFactory = factory.CreateFactoryWithAccessType(
            accessType,
            ConfigureExternalClients);

        var client = appFactory.CreateClient();

        var chatId = TestChatIds.Next();
        var cachedLink = $"https://github.com/test/cached_{Guid.NewGuid():N}";

        await factory.SetRawCacheValueAsync(
            chatId,
            new ListLinksResponse
            {
                Links =
                [
                    new LinkResponse
                    {
                        Id = 123,
                        Url = cachedLink,
                        Tags = [],
                        Filters = []
                    }
                ],
                Size = 1
            },
            TimeSpan.FromMinutes(1));

        var response = await client.SendAsync(
            CreateLinksRequest(HttpMethod.Get, "/links", chatId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ListLinksResponse>();

        Assert.NotNull(body);
        Assert.Equal(1, body.Size);
        Assert.Contains(body.Links, item => item.Url.ToString() == cachedLink);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task GetLinks_WhenClientSideCachingEnabled_ShouldServeRepeatedCacheHitWithoutValkeyGet(string accessType)
    {
        await using var appFactory = factory.CreateFactoryWithAccessType(
            accessType,
            ConfigureExternalClients);

        var client = appFactory.CreateClient();

        var chatId = TestChatIds.Next();
        var cachedLink = $"https://github.com/test/client_cached_{Guid.NewGuid():N}";

        await factory.SetRawCacheValueAsync(
            chatId,
            new ListLinksResponse
            {
                Links =
                [
                    new LinkResponse
                    {
                        Id = 456,
                        Url = cachedLink,
                        Tags = [],
                        Filters = []
                    }
                ],
                Size = 1
            },
            TimeSpan.FromMinutes(1));

        var firstResponse = await client.SendAsync(
            CreateLinksRequest(HttpMethod.Get, "/links", chatId));

        firstResponse.EnsureSuccessStatusCode();

        await factory.ResetValkeyCommandStatsAsync();

        var secondResponse = await client.SendAsync(
            CreateLinksRequest(HttpMethod.Get, "/links", chatId));

        secondResponse.EnsureSuccessStatusCode();

        var body = await secondResponse.Content.ReadFromJsonAsync<ListLinksResponse>();

        Assert.NotNull(body);
        Assert.Equal(1, body.Size);
        Assert.Contains(body.Links, item => item.Url.ToString() == cachedLink);

        var getCommandCalls = await factory.GetValkeyGetCommandCountAsync();

        Assert.Equal(0, getCommandCalls);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task GetLinks_CacheEntry_ShouldDisappearAfterConfiguredTtl(string accessType)
    {
        await using var appFactory = factory.CreateFactoryWithAccessType(
            accessType,
            ConfigureExternalClients);

        var client = appFactory.CreateClient();

        var chatId = TestChatIds.Next();
        var link = $"https://github.com/test/repo_{Guid.NewGuid():N}";

        await RegisterChatAsync(client, chatId);
        await AddLinkAsync(client, chatId, link);

        var firstResponse = await GetLinksAsync(client, chatId);

        Assert.Equal(1, firstResponse.Size);
        Assert.Contains(firstResponse.Links, item => item.Url.ToString() == link);

        var cachedBeforeTtl = await factory.GetRawCacheValueAsync(chatId);

        Assert.False(string.IsNullOrWhiteSpace(cachedBeforeTtl));

        await factory.WaitUntilCacheMissingAsync(chatId, TimeSpan.FromSeconds(10));

        var cachedAfterTtl = await factory.GetRawCacheValueAsync(chatId);

        Assert.Null(cachedAfterTtl);

        var secondResponse = await GetLinksAsync(client, chatId);

        Assert.Equal(1, secondResponse.Size);
        Assert.Contains(secondResponse.Links, item => item.Url.ToString() == link);

        var cachedAfterSecondRequest = await factory.GetRawCacheValueAsync(chatId);

        Assert.False(string.IsNullOrWhiteSpace(cachedAfterSecondRequest));
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task AddLink_ShouldInvalidateCachedList(string accessType)
    {
        await using var appFactory = factory.CreateFactoryWithAccessType(
            accessType,
            ConfigureExternalClients);

        var client = appFactory.CreateClient();

        var chatId = TestChatIds.Next();
        var firstLink = $"https://github.com/test/first_{Guid.NewGuid():N}";
        var secondLink = $"https://github.com/test/second_{Guid.NewGuid():N}";

        await RegisterChatAsync(client, chatId);
        await AddLinkAsync(client, chatId, firstLink);

        var firstResponse = await GetLinksAsync(client, chatId);

        Assert.Equal(1, firstResponse.Size);
        Assert.Contains(firstResponse.Links, item => item.Url.ToString() == firstLink);

        var cachedBeforeAddingSecondLink = await factory.GetRawCacheValueAsync(chatId);

        Assert.False(string.IsNullOrWhiteSpace(cachedBeforeAddingSecondLink));

        await AddLinkAsync(client, chatId, secondLink);

        var cachedAfterAddingSecondLink = await factory.GetRawCacheValueAsync(chatId);

        Assert.Null(cachedAfterAddingSecondLink);

        var responseAfterInvalidation = await GetLinksAsync(client, chatId);

        Assert.Equal(2, responseAfterInvalidation.Size);
        Assert.Contains(responseAfterInvalidation.Links, item => item.Url.ToString() == firstLink);
        Assert.Contains(responseAfterInvalidation.Links, item => item.Url.ToString() == secondLink);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task RemoveLink_ShouldInvalidateCachedList(string accessType)
    {
        await using var appFactory = factory.CreateFactoryWithAccessType(
            accessType,
            ConfigureExternalClients);

        var client = appFactory.CreateClient();

        var chatId = TestChatIds.Next();
        var firstLink = $"https://github.com/test/first_{Guid.NewGuid():N}";
        var secondLink = $"https://github.com/test/second_{Guid.NewGuid():N}";

        await RegisterChatAsync(client, chatId);
        await AddLinkAsync(client, chatId, firstLink);
        await AddLinkAsync(client, chatId, secondLink);

        var firstResponse = await GetLinksAsync(client, chatId);

        Assert.Equal(2, firstResponse.Size);
        Assert.Contains(firstResponse.Links, item => item.Url.ToString() == firstLink);
        Assert.Contains(firstResponse.Links, item => item.Url.ToString() == secondLink);

        var cachedBeforeRemovingLink = await factory.GetRawCacheValueAsync(chatId);

        Assert.False(string.IsNullOrWhiteSpace(cachedBeforeRemovingLink));

        await RemoveLinkAsync(client, chatId, firstLink);

        var cachedAfterRemovingLink = await factory.GetRawCacheValueAsync(chatId);

        Assert.Null(cachedAfterRemovingLink);

        var responseAfterInvalidation = await GetLinksAsync(client, chatId);

        Assert.Equal(1, responseAfterInvalidation.Size);
        Assert.DoesNotContain(responseAfterInvalidation.Links, item => item.Url.ToString() == firstLink);
        Assert.Contains(responseAfterInvalidation.Links, item => item.Url.ToString() == secondLink);
    }
}
