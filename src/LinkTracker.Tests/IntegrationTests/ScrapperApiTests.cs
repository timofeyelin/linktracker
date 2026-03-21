using System.Net;
using System.Net.Http.Json;
using Dapper;
using LinkTracker.Scrapper;
using LinkTracker.Scrapper.Core.Abstractions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NSubstitute;

namespace LinkTracker.Tests.IntegrationTests;

public class ScrapperApiTests : IClassFixture<ScrapperTestFactory>
{
    private readonly HttpClient _client;
    private readonly WebApplicationFactory<ScrapperApiMarker> _customFactory;
    private readonly ScrapperTestFactory _factory;

    public ScrapperApiTests(ScrapperTestFactory factory)
    {
        _factory = factory;

        _customFactory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(Substitute.For<IGithubClient>());
                services.AddSingleton(Substitute.For<IStackOverflowClient>());
                services.AddSingleton(Substitute.For<IBotClient>());
            });
        });

        _client = _customFactory.CreateClient();
    }

    [Trait("Category", "Integration")]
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

    [Trait("Category", "Integration")]
    [Fact]
    public async Task AddLink_ShouldSaveToDatabase()
    {
        var chatId = Random.Shared.NextInt64(10000, 99999);
        var uniqueLink = $"https://github.com/test/repo_{Guid.NewGuid()}";

        await _client.PostAsync($"/tg-chat/{chatId}", null);
        var addResponse = await _client.SendAsync(CreateRequest(HttpMethod.Post, "/links", chatId, new { link = uniqueLink }));

        Assert.Equal(HttpStatusCode.OK, addResponse.StatusCode);

        var getResponse = await _client.SendAsync(CreateRequest(HttpMethod.Get, "/links", chatId));
        var content = await getResponse.Content.ReadAsStringAsync();

        Assert.Contains(uniqueLink, content);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task RemoveLink_ShouldBeAbsentFromDatabase()
    {
        var chatId = Random.Shared.NextInt64(10000, 99999);
        var uniqueLink = $"https://github.com/test/repo_{Guid.NewGuid()}";

        await _client.PostAsync($"/tg-chat/{chatId}", null);
        await _client.SendAsync(CreateRequest(HttpMethod.Post, "/links", chatId, new { link = uniqueLink }));

        var deleteResponse = await _client.SendAsync(CreateRequest(HttpMethod.Delete, "/links", chatId, new { link = uniqueLink }));
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        var getResponse = await _client.SendAsync(CreateRequest(HttpMethod.Get, "/links", chatId));
        var content = await getResponse.Content.ReadAsStringAsync();

        Assert.DoesNotContain(uniqueLink, content);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task AddDuplicateLink_ShouldReturnError()
    {
        var chatId = Random.Shared.NextInt64(10000, 99999);
        var uniqueLink = $"https://github.com/test/repo_{Guid.NewGuid()}";

        await _client.PostAsync($"/tg-chat/{chatId}", null);
        await _client.SendAsync(CreateRequest(HttpMethod.Post, "/links", chatId, new { link = uniqueLink }));

        var duplicateResponse = await _client.SendAsync(CreateRequest(HttpMethod.Post, "/links", chatId, new { link = uniqueLink }));

        Assert.NotEqual(HttpStatusCode.OK, duplicateResponse.StatusCode);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task Migrations_ShouldApplySuccessfullyOnStartup()
    {
        var configuration = _factory.Services.GetRequiredService<IConfiguration>();
        var connectionString = configuration.GetConnectionString("DefaultConnection")!;

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        var tableExists = await connection.ExecuteScalarAsync<bool>("SELECT EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'links');");

        Assert.True(tableExists);
    }
}