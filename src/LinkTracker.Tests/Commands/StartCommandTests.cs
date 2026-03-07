using LinkTracker.Bot.Commands;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands;

public class StartCommandTests
{
    private readonly ITelegramBotClient _botClientMock;
    private readonly StartCommand _command;

    public StartCommandTests()
    {
        _botClientMock = Substitute.For<ITelegramBotClient>();
        var loggerMock = Substitute.For<ILogger<StartCommand>>();

        _command = new StartCommand(loggerMock);
    }

    [Fact]
    public async Task StartCommand_ShouldSendWelcomeMessage()
    {
        var message = new Message { Chat = new Chat { Id = 12345 }, From = new User { FirstName = "Tim" }, Text = "/start" };

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req => req.Text != null && req.Text.Contains("Привет")),
            Arg.Any<CancellationToken>()
        );
    }
}