using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests;

public class BotCommandsTests
{
    private readonly ITelegramBotClient _botClientMock;
    private readonly UpdateHandler _handler;
    private readonly ILogger<UpdateHandler> _loggerMock;

    public BotCommandsTests()
    {
        _botClientMock = Substitute.For<ITelegramBotClient>();
        _loggerMock = Substitute.For<ILogger<UpdateHandler>>();
        var emptyCommandsList = new List<IBotCommand>();
        _handler = new UpdateHandler(emptyCommandsList, _loggerMock);
    }


    [Fact]
    public async Task UpdateHandler_UnknownCommand_ShouldSendErrorMessage()
    {
        var update = new Update { Message = new Message { Chat = new Chat { Id = 12345 }, Text = "/unknown" } };

        await _handler.HandleUpdateAsync(_botClientMock, update, CancellationToken.None);

        _loggerMock.ReceivedWithAnyArgs().Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object>(),
            Arg.Any<Exception>(),
            Arg.Any<Func<object, Exception?, string>>());

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req => req.Text.Contains("Неизвестная команда")),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task UpdateHandler_KnownCommand_ShouldExecuteCommand()
    {
        var knownCommandMock = Substitute.For<IBotCommand>();
        knownCommandMock.Command.Returns("/start");

        var handler = new UpdateHandler(new[] { knownCommandMock }, _loggerMock);

        var update = new Update { Message = new Message { Chat = new Chat { Id = 12345 }, Text = "/start" } };

        await handler.HandleUpdateAsync(_botClientMock, update, CancellationToken.None);

        await knownCommandMock.Received(1).ExecuteAsync(
            _botClientMock,
            update.Message,
            Arg.Any<CancellationToken>()
        );

        await _botClientMock.DidNotReceive().SendRequest(
            Arg.Any<SendMessageRequest>(),
            Arg.Any<CancellationToken>()
        );
    }
}