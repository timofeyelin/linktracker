using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;
using LinkTracker.Bot.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Services;

public class BotCommandsTests
{
    [Fact]
    public async Task UpdateHandler_UnknownCommand_ShouldSendErrorMessage()
    {
        var botClientSub = Substitute.For<ITelegramBotClient>();
        var loggerSub = Substitute.For<ILogger<UpdateHandler>>();
        var stateManagerSub = Substitute.For<IUserStateManager>();

        stateManagerSub.GetState(Arg.Any<long>()).Returns(UserState.None);

        var emptyCommandsList = new List<IBotCommand>();
        var emptyHandlersList = new List<IStateHandler>();

        var handler = new UpdateHandler(emptyCommandsList, emptyHandlersList, loggerSub, stateManagerSub);

        var update = new Update
        {
            Message = new Message
            {
                Chat = new Chat { Id = 12345 },
                Text = "/unknown",
            },
        };

        await handler.HandleUpdateAsync(botClientSub, update, CancellationToken.None);

        await botClientSub.Received(1).SendRequest(Arg.Is<SendMessageRequest>(req => req.Text.Contains("Неизвестная команда")), Arg.Any<CancellationToken>());

        stateManagerSub.Received(1).ClearState(12345);
    }

    [Fact]
    public async Task UpdateHandler_KnownCommand_ShouldExecuteCommand()
    {
        var botClientSub = Substitute.For<ITelegramBotClient>();
        var loggerSub = Substitute.For<ILogger<UpdateHandler>>();
        var stateManagerSub = Substitute.For<IUserStateManager>();

        stateManagerSub.GetState(Arg.Any<long>()).Returns(UserState.None);

        var knownCommandMock = Substitute.For<IBotCommand>();
        knownCommandMock.Command.Returns("/start");

        var emptyHandlersList = new List<IStateHandler>();

        var handler = new UpdateHandler(new[] { knownCommandMock }, emptyHandlersList, loggerSub, stateManagerSub);

        var update = new Update
        {
            Message = new Message
            {
                Chat = new Chat { Id = 12345 },
                Text = "/start",
            },
        };

        await handler.HandleUpdateAsync(botClientSub, update, CancellationToken.None);

        await knownCommandMock.Received(1).ExecuteAsync(botClientSub, update.Message, Arg.Any<CancellationToken>());

        await botClientSub.DidNotReceive().SendRequest(Arg.Any<SendMessageRequest>(), Arg.Any<CancellationToken>());
    }
}
