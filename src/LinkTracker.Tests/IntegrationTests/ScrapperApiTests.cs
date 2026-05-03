using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Core.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NSubstitute;

namespace LinkTracker.Tests.IntegrationTests;

[Trait("Category", "Integration")]
[Trait("Group", "Scrapper")]
[Collection("Database")]
public class ScrapperApiTests(ScrapperTestFactory factory)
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
        var chatId = TestChatIds.Next();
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
        var chatId = TestChatIds.Next();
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
        var chatId = TestChatIds.Next();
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

    [Fact]
    public async Task SqlUnitOfWork_WhenNotCommitted_ShouldRollbackOutboxAndLinkUpdate()
    {
        await using var sqlFactory = factory.WithWebHostBuilder(builder => builder.UseSetting("access-type", "SQL"));
        var chatId = TestChatIds.Next();
        var linkUrl = $"https://github.com/test/repo_{Guid.NewGuid():N}";
        TrackedLink trackedLink;

        await using (var setupScope = sqlFactory.Services.CreateAsyncScope())
        {
            var chatRepository = setupScope.ServiceProvider.GetRequiredService<ITgChatRepository>();
            var linkRepository = setupScope.ServiceProvider.GetRequiredService<ILinkRepository>();

            await chatRepository.AddAsync(chatId, CancellationToken.None);
            trackedLink = (await linkRepository.AddAsync(chatId, linkUrl, "github", [], [], CancellationToken.None))!;
        }

        var messageId = Guid.NewGuid();
        var futureUpdatedAt = DateTimeOffset.UtcNow.AddDays(1);

        await using (var rollbackScope = sqlFactory.Services.CreateAsyncScope())
        {
            var unitOfWork = rollbackScope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            await unitOfWork.BeginAsync(CancellationToken.None);
            await unitOfWork.Outboxes.AddAsync(
                new OutboxMessage
                {
                    Id = messageId,
                    EventType = OutboxEventType.LinkUpdate,
                    Payload = JsonSerializer.Serialize(
                        new LinkUpdate
                        {
                            Id = trackedLink.Id,
                            Url = trackedLink.Url,
                            Description = "rollback check",
                            ChatIds = [chatId],
                        }
                    ),
                    CreatedAt = DateTimeOffset.UtcNow,
                },
                CancellationToken.None
            );
            await unitOfWork.Links.UpdateLinkLastUpdatedAsync(trackedLink.Id, futureUpdatedAt, CancellationToken.None);
        }

        await using var assertScope = sqlFactory.Services.CreateAsyncScope();
        var dataSource = assertScope.ServiceProvider.GetRequiredService<NpgsqlDataSource>();
        await using var connection = await dataSource.OpenConnectionAsync();

        var outboxExists = await connection.ExecuteScalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM outbox_messages WHERE id = @MessageId);", new { MessageId = messageId });
        var linkUpdateRolledBack = await connection.ExecuteScalarAsync<bool>("SELECT last_observed_update_at < @Threshold FROM links WHERE id = @LinkId;", new { Threshold = futureUpdatedAt.AddHours(-12), LinkId = trackedLink.Id });

        Assert.False(outboxExists);
        Assert.True(linkUpdateRolledBack);
    }

    [Theory]
    [InlineData("ORM")]
    [InlineData("SQL")]
    public async Task RemoveLink_FromNonExistentChat_ShouldReturnNotOk(string accessType)
    {
        var client = GetClient(accessType);
        var chatId = TestChatIds.Next();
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
        var existingChatId = TestChatIds.Next();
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
        var chatId = TestChatIds.Next();
        var uniqueLink = $"https://github.com/test/repo_{Guid.NewGuid()}";

        (await client.PostAsync($"/tg-chat/{chatId}", null)).EnsureSuccessStatusCode();
        (await client.DeleteAsync($"/tg-chat/{chatId}")).EnsureSuccessStatusCode();

        var addResponse = await client.SendAsync(CreateRequest(HttpMethod.Post, "/links", chatId, new { link = uniqueLink }));

        Assert.NotEqual(HttpStatusCode.OK, addResponse.StatusCode);
    }
}
