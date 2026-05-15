using System.Net;
using System.Net.Http.Json;
using LinkTracker.Bot;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.DTO;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using Telegram.Bot;

namespace LinkTracker.Tests.IntegrationTests;

[Trait("Category", "Integration")]
[Trait("Group", "RateLimiting")]
public class RateLimitingTests
{
    [Fact]
    public async Task Request_WhenIpLimitExceeded_ShouldReturnTooManyRequests()
    {
        await using var factory = new WebApplicationFactory<BotApiMarker>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimiting:PermitLimit", "1");
            builder.UseSetting("RateLimiting:Window", "00:01:00");
            builder.UseSetting("RateLimiting:QueueLimit", "0");

            builder.ConfigureTestServices(services =>
            {
                foreach (var descriptor in services.Where(d => d.ServiceType == typeof(IHostedService)).ToList())
                {
                    services.Remove(descriptor);
                }

                services.AddSingleton(Substitute.For<ITelegramBotClient>());
                services.AddSingleton(Substitute.For<IScrapperClient>());
            });
        });
        var client = factory.CreateClient();
        var update = new LinkUpdate
        {
            Id = 1,
            Url = "https://github.com/test/test",
            Description = "тест rate limiting",
            ChatIds = [12345L],
        };

        var firstResponse = await client.PostAsJsonAsync("/updates", update);
        var secondResponse = await client.PostAsJsonAsync("/updates", update);

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, secondResponse.StatusCode);
    }
}
