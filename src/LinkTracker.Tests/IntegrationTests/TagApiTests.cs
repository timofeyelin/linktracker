using System.Net;
using System.Net.Http.Json;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace LinkTracker.Tests.IntegrationTests;

[Trait("Category", "Integration")]
[Trait("Group", "Tags")]
[Collection("Database")]
public class TagApiTests(ScrapperTestFactory factory)
{
    private HttpClient GetClient(string accessType)
    {
        return factory.CreateClientWithAccessType(
            accessType,
            services =>
            {
                services.AddSingleton(Substitute.For<IGithubClient>());
                services.AddSingleton(Substitute.For<IStackOverflowClient>());
                services.AddSingleton(Substitute.For<IBotClient>());
            }
        );
    }

    private async Task<long> CreateChatAndGetId(HttpClient client)
    {
        var chatId = TestChatIds.Next();
        (await client.PostAsync($"/tg-chat/{chatId}", null)).EnsureSuccessStatusCode();
        return chatId;
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task GetAllTags_WhenNoTags_ShouldReturnEmptyList(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = await CreateChatAndGetId(client);

        var response = await client.GetAsync($"/tg-chat/{chatId}/tags");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var tags = await response.Content.ReadFromJsonAsync<List<string>>();
        Assert.NotNull(tags);
        Assert.Empty(tags);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task GetAllTags_ShouldReturnAllAddedTags(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = await CreateChatAndGetId(client);

        (await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = "tag1" })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = "tag2" })).EnsureSuccessStatusCode();

        var response = await client.GetAsync($"/tg-chat/{chatId}/tags");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var tags = await response.Content.ReadFromJsonAsync<List<string>>();
        Assert.NotNull(tags);
        Assert.Equal(2, tags.Count);
        Assert.Contains("tag1", tags);
        Assert.Contains("tag2", tags);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task GetAllTags_Pagination_ShouldReturnCorrectPage(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = await CreateChatAndGetId(client);

        for (var i = 1; i <= 5; i++)
        {
            (await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = $"tag{i}" })).EnsureSuccessStatusCode();
        }

        var response = await client.GetAsync($"/tg-chat/{chatId}/tags?limit=2&offset=2");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var tags = await response.Content.ReadFromJsonAsync<List<string>>();
        Assert.NotNull(tags);
        Assert.Equal(2, tags.Count);
        Assert.Contains("tag3", tags);
        Assert.Contains("tag4", tags);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task AddTag_ShouldReturnCreated(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = await CreateChatAndGetId(client);
        var tagName = $"tag_{Guid.NewGuid():N}";

        var response = await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = tagName });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task AddTag_ShouldPersistInDatabase(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = await CreateChatAndGetId(client);
        var tagName = $"tag_{Guid.NewGuid():N}";

        (await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = tagName })).EnsureSuccessStatusCode();

        var getResponse = await client.GetAsync($"/tg-chat/{chatId}/tags");
        var tags = await getResponse.Content.ReadFromJsonAsync<List<string>>();
        Assert.Contains(tagName, tags);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task AddTag_WhenDuplicate_ShouldReturnConflict(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = await CreateChatAndGetId(client);
        var tagName = $"tag_{Guid.NewGuid():N}";

        (await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = tagName })).EnsureSuccessStatusCode();
        var duplicateResponse = await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = tagName });

        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task AddTag_WhenDuplicateDifferentCase_ShouldReturnConflict(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = await CreateChatAndGetId(client);
        var tagName = $"MyTag_{Guid.NewGuid():N}";

        (await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = tagName })).EnsureSuccessStatusCode();
        var duplicateResponse = await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = tagName.ToLower() });

        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task AddTag_WhenEmptyName_ShouldReturnBadRequest(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = await CreateChatAndGetId(client);

        var response = await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task RemoveTag_ShouldReturnNoContent(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = await CreateChatAndGetId(client);
        var tagName = $"tag_{Guid.NewGuid():N}";

        (await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = tagName })).EnsureSuccessStatusCode();

        var deleteResponse = await client.DeleteAsync($"/tg-chat/{chatId}/tags?tagName={tagName}");

        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task RemoveTag_ShouldRemoveFromDatabase(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = await CreateChatAndGetId(client);
        var tagName = $"tag_{Guid.NewGuid():N}";

        (await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = tagName })).EnsureSuccessStatusCode();
        (await client.DeleteAsync($"/tg-chat/{chatId}/tags?tagName={tagName}")).EnsureSuccessStatusCode();

        var getResponse = await client.GetAsync($"/tg-chat/{chatId}/tags");
        var tags = await getResponse.Content.ReadFromJsonAsync<List<string>>();
        Assert.DoesNotContain(tagName, tags);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task RemoveTag_WhenNotExists_ShouldReturnNotFound(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = await CreateChatAndGetId(client);

        var deleteResponse = await client.DeleteAsync($"/tg-chat/{chatId}/tags?tagName=non-existing-tag");

        Assert.Equal(HttpStatusCode.NotFound, deleteResponse.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task UpdateTag_ShouldReturnOk(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = await CreateChatAndGetId(client);
        var oldName = $"tag_{Guid.NewGuid():N}";
        var newName = $"tag_{Guid.NewGuid():N}";

        (await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = oldName })).EnsureSuccessStatusCode();

        var updateResponse = await client.PutAsJsonAsync($"/tg-chat/{chatId}/tags", new UpdateTagRequest { OldName = oldName, NewName = newName });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task UpdateTag_ShouldUpdateInDatabase(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = await CreateChatAndGetId(client);
        var oldName = $"tag_{Guid.NewGuid():N}";
        var newName = $"tag_{Guid.NewGuid():N}";

        (await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = oldName })).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync($"/tg-chat/{chatId}/tags", new UpdateTagRequest { OldName = oldName, NewName = newName })).EnsureSuccessStatusCode();

        var getResponse = await client.GetAsync($"/tg-chat/{chatId}/tags");
        var tags = await getResponse.Content.ReadFromJsonAsync<List<string>>();

        Assert.DoesNotContain(oldName, tags);
        Assert.Contains(newName, tags);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task UpdateTag_WhenOldNameNotExists_ShouldReturnNotFound(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = await CreateChatAndGetId(client);

        var updateResponse = await client.PutAsJsonAsync($"/tg-chat/{chatId}/tags", new UpdateTagRequest { OldName = "non-existing", NewName = "new-name" });

        Assert.Equal(HttpStatusCode.NotFound, updateResponse.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task UpdateTag_WhenNewNameAlreadyExists_ShouldReturnConflict(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = await CreateChatAndGetId(client);
        var tag1 = $"tag_{Guid.NewGuid():N}";
        var tag2 = $"tag_{Guid.NewGuid():N}";

        (await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = tag1 })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync($"/tg-chat/{chatId}/tags", new AddTagRequest { Name = tag2 })).EnsureSuccessStatusCode();

        var updateResponse = await client.PutAsJsonAsync($"/tg-chat/{chatId}/tags", new UpdateTagRequest { OldName = tag1, NewName = tag2 });

        Assert.Equal(HttpStatusCode.Conflict, updateResponse.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task Tags_ShouldBeIsolatedBetweenChats(string accessType)
    {
        var client = GetClient(accessType);
        var chatId1 = await CreateChatAndGetId(client);
        var chatId2 = await CreateChatAndGetId(client);
        var tagName = $"shared_tag_{Guid.NewGuid():N}";

        (await client.PostAsJsonAsync($"/tg-chat/{chatId1}/tags", new AddTagRequest { Name = tagName })).EnsureSuccessStatusCode();

        var response1 = await client.GetAsync($"/tg-chat/{chatId1}/tags");
        var tags1 = await response1.Content.ReadFromJsonAsync<List<string>>();

        var response2 = await client.GetAsync($"/tg-chat/{chatId2}/tags");
        var tags2 = await response2.Content.ReadFromJsonAsync<List<string>>();

        Assert.Contains(tagName, tags1);
        Assert.DoesNotContain(tagName, tags2);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task SameTagName_CanExistInDifferentChats(string accessType)
    {
        var client = GetClient(accessType);
        var chatId1 = await CreateChatAndGetId(client);
        var chatId2 = await CreateChatAndGetId(client);
        var tagName = $"common_tag_{Guid.NewGuid():N}";

        var response1 = await client.PostAsJsonAsync($"/tg-chat/{chatId1}/tags", new AddTagRequest { Name = tagName });
        var response2 = await client.PostAsJsonAsync($"/tg-chat/{chatId2}/tags", new AddTagRequest { Name = tagName });

        Assert.Equal(HttpStatusCode.Created, response1.StatusCode);
        Assert.Equal(HttpStatusCode.Created, response2.StatusCode);
    }
}
