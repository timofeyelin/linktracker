using System.Net;
using System.Net.Http.Json;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace LinkTracker.Tests.IntegrationTests;

[Trait("Category", "Integration")]
[Collection("Database")]
public class TgChatApiTests(ScrapperTestFactory factory)
{
    private HttpClient GetClient(string accessType)
    {
        return factory.CreateClientWithAccessType(accessType, services =>
        {
            services.AddSingleton(Substitute.For<IGithubClient>());
            services.AddSingleton(Substitute.For<IStackOverflowClient>());
            services.AddSingleton(Substitute.For<IBotClient>());
        });
    }

    private HttpRequestMessage CreateLinksRequest(HttpMethod method, string path, long chatId, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("Tg-Chat-Id", chatId.ToString());
        if (body != null)
        {
            request.Content = JsonContent.Create(body);
        }

        return request;
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task DeleteChat_ShouldNotAffectOtherChats(string accessType)
    {
        var client = GetClient(accessType);
        var chatId1 = Random.Shared.NextInt64(10000, 99999);
        var chatId2 = Random.Shared.NextInt64(10000, 99999);
        var link = $"https://github.com/test/repo_{Guid.NewGuid()}";
        var tagName = $"tag_{Guid.NewGuid():N}";

        (await client.PostAsync($"/tg-chat/{chatId1}", null)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/tg-chat/{chatId2}", null)).EnsureSuccessStatusCode();

        (await client.SendAsync(CreateLinksRequest(HttpMethod.Post, "/links", chatId1, new { link }))).EnsureSuccessStatusCode();
        (await client.SendAsync(CreateLinksRequest(HttpMethod.Post, "/links", chatId2, new { link }))).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync($"/tg-chat/{chatId1}/tags", new AddTagRequest { Name = tagName })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync($"/tg-chat/{chatId2}/tags", new AddTagRequest { Name = tagName })).EnsureSuccessStatusCode();

        (await client.DeleteAsync($"/tg-chat/{chatId1}")).EnsureSuccessStatusCode();

        var getLinksResponse = await client.SendAsync(CreateLinksRequest(HttpMethod.Get, "/links", chatId2));
        var linksContent = await getLinksResponse.Content.ReadAsStringAsync();
        Assert.Contains(link, linksContent);

        var getTagsResponse = await client.GetAsync($"/tg-chat/{chatId2}/tags");
        var tags = await getTagsResponse.Content.ReadFromJsonAsync<List<string>>();
        Assert.Contains(tagName, tags);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task RegisterChat_ShouldReturnOk(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = Random.Shared.NextInt64(10000, 99999);

        var response = await client.PostAsync($"/tg-chat/{chatId}", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task RegisterChat_WhenAlreadyExists_ShouldReturnConflict(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = Random.Shared.NextInt64(10000, 99999);

        (await client.PostAsync($"/tg-chat/{chatId}", null)).EnsureSuccessStatusCode();
        var duplicateResponse = await client.PostAsync($"/tg-chat/{chatId}", null);

        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task RegisterChat_ShouldAllowAddingLinks(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = Random.Shared.NextInt64(10000, 99999);
        var link = $"https://github.com/test/repo_{Guid.NewGuid()}";

        (await client.PostAsync($"/tg-chat/{chatId}", null)).EnsureSuccessStatusCode();
        var addLinkResponse = await client.SendAsync(
            CreateLinksRequest(HttpMethod.Post, "/links", chatId, new { link }));

        Assert.Equal(HttpStatusCode.OK, addLinkResponse.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task RegisterChat_ShouldAllowAddingTags(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = Random.Shared.NextInt64(10000, 99999);

        (await client.PostAsync($"/tg-chat/{chatId}", null)).EnsureSuccessStatusCode();
        var addTagResponse = await client.PostAsJsonAsync(
            $"/tg-chat/{chatId}/tags", new AddTagRequest { Name = "test-tag" });

        Assert.Equal(HttpStatusCode.Created, addTagResponse.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task DeleteChat_ShouldReturnOk(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = Random.Shared.NextInt64(10000, 99999);

        (await client.PostAsync($"/tg-chat/{chatId}", null)).EnsureSuccessStatusCode();
        var deleteResponse = await client.DeleteAsync($"/tg-chat/{chatId}");

        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task DeleteChat_WhenNotExists_ShouldReturnNotFound(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = Random.Shared.NextInt64(10000, 99999);

        var deleteResponse = await client.DeleteAsync($"/tg-chat/{chatId}");

        Assert.Equal(HttpStatusCode.NotFound, deleteResponse.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task DeleteChat_ShouldAllowReRegistration(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = Random.Shared.NextInt64(10000, 99999);

        (await client.PostAsync($"/tg-chat/{chatId}", null)).EnsureSuccessStatusCode();
        (await client.DeleteAsync($"/tg-chat/{chatId}")).EnsureSuccessStatusCode();
        var reRegisterResponse = await client.PostAsync($"/tg-chat/{chatId}", null);

        Assert.Equal(HttpStatusCode.OK, reRegisterResponse.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task DeleteChat_ShouldDeleteAssociatedLinks(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = Random.Shared.NextInt64(10000, 99999);
        var link = $"https://github.com/test/repo_{Guid.NewGuid()}";

        (await client.PostAsync($"/tg-chat/{chatId}", null)).EnsureSuccessStatusCode();
        (await client.SendAsync(CreateLinksRequest(HttpMethod.Post, "/links", chatId, new { link }))).EnsureSuccessStatusCode();

        (await client.DeleteAsync($"/tg-chat/{chatId}")).EnsureSuccessStatusCode();

        (await client.PostAsync($"/tg-chat/{chatId}", null)).EnsureSuccessStatusCode();
        var getLinksResponse = await client.SendAsync(CreateLinksRequest(HttpMethod.Get, "/links", chatId));
        var content = await getLinksResponse.Content.ReadAsStringAsync();

        Assert.DoesNotContain(link, content);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task DeleteChat_ShouldDeleteAssociatedTags(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = Random.Shared.NextInt64(10000, 99999);
        var tagName = $"tag_{Guid.NewGuid():N}";

        (await client.PostAsync($"/tg-chat/{chatId}", null)).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = tagName })).EnsureSuccessStatusCode();

        (await client.DeleteAsync($"/tg-chat/{chatId}")).EnsureSuccessStatusCode();

        (await client.PostAsync($"/tg-chat/{chatId}", null)).EnsureSuccessStatusCode();
        var getTagsResponse = await client.GetAsync($"/tg-chat/{chatId}/tags");
        var tags = await getTagsResponse.Content.ReadFromJsonAsync<List<string>>();

        Assert.DoesNotContain(tagName, tags);
    }
}