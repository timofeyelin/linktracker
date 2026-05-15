using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace LinkTracker.Tests.Services;

public class FallbackMessageSenderTests
{
    [Fact]
    public async Task SendAsync_WhenHttpTransportUnavailable_ShouldSendViaKafka()
    {
        var httpSender = Substitute.For<IHttpNotificationSender>();
        var kafkaSender = Substitute.For<IKafkaNotificationSender>();
        var sender = new FallbackMessageSender(httpSender, kafkaSender, NullLogger<FallbackMessageSender>.Instance);
        var update = CreateUpdate();
        var eventId = Guid.NewGuid();

        httpSender.SendAsync(update, eventId, Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new HttpRequestException("HTTP-транспорт недоступен"));

        await sender.SendAsync(update, eventId);

        await httpSender.Received(1).SendAsync(update, eventId, Arg.Any<CancellationToken>());
        await kafkaSender.Received(1).SendAsync(update, eventId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendAsync_WhenHttpFailsWithUnexpectedError_ShouldNotHideError()
    {
        var httpSender = Substitute.For<IHttpNotificationSender>();
        var kafkaSender = Substitute.For<IKafkaNotificationSender>();
        var sender = new FallbackMessageSender(httpSender, kafkaSender, NullLogger<FallbackMessageSender>.Instance);
        var update = CreateUpdate();
        var eventId = Guid.NewGuid();

        httpSender.SendAsync(update, eventId, Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new InvalidOperationException("Неожиданная ошибка"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendAsync(update, eventId));
        await kafkaSender.DidNotReceive().SendAsync(Arg.Any<LinkUpdate>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    private static LinkUpdate CreateUpdate()
    {
        return new LinkUpdate
        {
            Id = 10,
            Url = "https://github.com/test/repo",
            Description = "тест fallback",
            ChatIds = [12345L],
        };
    }
}
