using System.Net;
using System.Net.Http.Json;
using LinkTracker.Bot;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.DTO;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using Telegram.Bot;

namespace LinkTracker.Tests.IntegrationTests;

[Trait("Category", "Integration")]
[Trait("Group", "BotConfig")]
public class BotApiTests : IClassFixture<WebApplicationFactory<BotApiMarker>>
{
    private readonly HttpClient _client;

    public BotApiTests(WebApplicationFactory<BotApiMarker> factory)
    {
        var factoryWithMocks = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                var telegramBotClientMock = Substitute.For<ITelegramBotClient>();

                var scrapperClientMock = Substitute.For<IScrapperClient>();

                services.RemoveAll<IHostedService>();

                services.AddSingleton(telegramBotClientMock);
                services.AddSingleton(scrapperClientMock);
            });
        });

        _client = factoryWithMocks.CreateClient();
    }

    [Fact]
    public async Task Test1_CorrectUpdate_ShouldReturnOk()
    {
        var validPayload = new LinkUpdate
        {
            Id = 1,
            Url = "https://github.com/test/test",
            Description = "Обновление",
            ChatIds = new[] { 12345L },
        };

        var response = await _client.PostAsJsonAsync("/updates", validPayload);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Test2_IncorrectUpdate_ShouldReturnBadRequest()
    {
        var invalidPayload = new { WrongField = "wrong data" };

        var response = await _client.PostAsJsonAsync("/updates", invalidPayload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
