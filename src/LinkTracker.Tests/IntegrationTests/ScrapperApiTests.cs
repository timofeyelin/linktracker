using System.Net;
using System.Net.Http.Json;
using Dapper;
using LinkTracker.Scrapper.Core.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NSubstitute;

namespace LinkTracker.Tests.IntegrationTests;

[Trait("Category", "Integration")]
[Collection("Database")]
public class ScrapperApiTests(ScrapperTestFactory factory)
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

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task AddLink_ShouldSaveToDatabase(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = Random.Shared.NextInt64(10000, 99999);
        var uniqueLink = $"https://github.com/test/repo_{Guid.NewGuid()}";

        (await client.PostAsync($"/tg-chat/{chatId}", null)).EnsureSuccessStatusCode();
        var addResponse = await client.SendAsync(CreateRequest(HttpMethod.Post, "/links", chatId, new { link = uniqueLink }));

        Assert.Equal(HttpStatusCode.OK, addResponse.StatusCode);

        var getResponse = await client.SendAsync(CreateRequest(HttpMethod.Get, "/links", chatId));
        var content = await getResponse.Content.ReadAsStringAsync();

        Assert.Contains(uniqueLink, content);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task RemoveLink_ShouldBeAbsentFromDatabase(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = Random.Shared.NextInt64(10000, 99999);
        var uniqueLink = $"https://github.com/test/repo_{Guid.NewGuid()}";

        (await client.PostAsync($"/tg-chat/{chatId}", null)).EnsureSuccessStatusCode();
        (await client.SendAsync(CreateRequest(HttpMethod.Post, "/links", chatId, new { link = uniqueLink }))).EnsureSuccessStatusCode();

        var deleteResponse = await client.SendAsync(CreateRequest(HttpMethod.Delete, "/links", chatId, new { link = uniqueLink }));
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        var getResponse = await client.SendAsync(CreateRequest(HttpMethod.Get, "/links", chatId));
        var content = await getResponse.Content.ReadAsStringAsync();

        Assert.DoesNotContain(uniqueLink, content);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task AddDuplicateLink_ShouldReturnError(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = Random.Shared.NextInt64(10000, 99999);
        var uniqueLink = $"https://github.com/test/repo_{Guid.NewGuid()}";

        (await client.PostAsync($"/tg-chat/{chatId}", null)).EnsureSuccessStatusCode();
        (await client.SendAsync(CreateRequest(HttpMethod.Post, "/links", chatId, new { link = uniqueLink }))).EnsureSuccessStatusCode();

        var duplicateResponse = await client.SendAsync(CreateRequest(HttpMethod.Post, "/links", chatId, new { link = uniqueLink }));

        Assert.NotEqual(HttpStatusCode.OK, duplicateResponse.StatusCode);
    }

    [Fact]
    public async Task Migrations_ShouldApplySuccessfullyOnStartup()
    {
        var configuration = factory.Services.GetRequiredService<IConfiguration>();
        var connectionString = configuration.GetConnectionString("DefaultConnection")!;

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        var tableExists = await connection.ExecuteScalarAsync<bool>("SELECT EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'links');");

        Assert.True(tableExists);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task RemoveLink_FromNonExistentChat_ShouldReturnNotOk(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = Random.Shared.NextInt64(10000, 99999);
        var nonExistentChatId = Random.Shared.NextInt64(100000, 999999);
        var uniqueLink = $"https://github.com/test/repo_{Guid.NewGuid()}";

        (await client.PostAsync($"/tg-chat/{chatId}", null)).EnsureSuccessStatusCode();
        (await client.SendAsync(CreateRequest(HttpMethod.Post, "/links", chatId, new { link = uniqueLink }))).EnsureSuccessStatusCode();

        var deleteResponse = await client.SendAsync(CreateRequest(HttpMethod.Delete, "/links", nonExistentChatId, new { link = uniqueLink }));

        Assert.NotEqual(HttpStatusCode.OK, deleteResponse.StatusCode);

        var getResponse = await client.SendAsync(CreateRequest(HttpMethod.Get, "/links", chatId));
        var content = await getResponse.Content.ReadAsStringAsync();
        Assert.Contains(uniqueLink, content);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task AddLink_ToNonExistentChat_ShouldReturnNotOk(string accessType)
    {
        var client = GetClient(accessType);
        var existingChatId = Random.Shared.NextInt64(10000, 99999);
        var nonExistentChatId = Random.Shared.NextInt64(100000, 999999);
        var uniqueLink = $"https://github.com/test/repo_{Guid.NewGuid()}";

        (await client.PostAsync($"/tg-chat/{existingChatId}", null)).EnsureSuccessStatusCode();

        var addResponse = await client.SendAsync(CreateRequest(HttpMethod.Post, "/links", nonExistentChatId, new { link = uniqueLink }));

        Assert.NotEqual(HttpStatusCode.OK, addResponse.StatusCode);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task AddLink_ToDeletedChat_ShouldReturnNotOk(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = Random.Shared.NextInt64(10000, 99999);
        var uniqueLink = $"https://github.com/test/repo_{Guid.NewGuid()}";

        (await client.PostAsync($"/tg-chat/{chatId}", null)).EnsureSuccessStatusCode();
        (await client.DeleteAsync($"/tg-chat/{chatId}")).EnsureSuccessStatusCode();

        var addResponse = await client.SendAsync(CreateRequest(HttpMethod.Post, "/links", chatId, new { link = uniqueLink }));

        Assert.NotEqual(HttpStatusCode.OK, addResponse.StatusCode);
    }
}