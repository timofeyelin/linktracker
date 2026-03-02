using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Domain;
using LinkTracker.Bot.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;


namespace LinkTracker.Tests;

public class BotCommandsTests
{
    [Fact]
    public async Task StartCommand_ShouldRegisterUser_AndSendWelcomeMessage()
    {
        var botClientSub = Substitute.For<ITelegramBotClient>();
        var userRepoSub = Substitute.For<IUserRepository>();
        var loggerSub = Substitute.For<ILogger<StartCommand>>();

        var startCommand = new StartCommand(userRepoSub, loggerSub);

        var message = new Message
        {
            Chat = new Chat { Id = 12345 },
            From = new User { Id = 12345, FirstName = "Tim" },
            Text = "/start"
        };

        await startCommand.ExecuteAsync(botClientSub, message, CancellationToken.None);

        await userRepoSub.Received(1).AddAsync(
            Arg.Is<AppUser>(u => u.TelegramId == 12345 && u.FirstName == "Tim"),
            Arg.Any<CancellationToken>());


        await botClientSub.Received(1).SendRequest<Message>(
            Arg.Is<SendMessageRequest>(req => req.Text.Contains("Привет")),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task HelpCommand_ShouldSendListOfCommands()
    {
        var botClientSub = Substitute.For<ITelegramBotClient>();
        var helpCommand = new HelpCommand();
        var message = new Message
        {
            Chat = new Chat { Id = 12345 },
            Text = "/help"
        };

        await helpCommand.ExecuteAsync(botClientSub, message, CancellationToken.None);

        // Проверяем, что бот ответил списком команд
        await botClientSub.Received(1).SendRequest<Message>(
            Arg.Is<SendMessageRequest>(req => req.Text.Contains("/start") && req.Text.Contains("/help")),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task UpdateHandler_UnknownCommand_ShouldSendErrorMessage()
    {
        var botClientSub = Substitute.For<ITelegramBotClient>();
        var loggerSub = Substitute.For<ILogger<UpdateHandler>>();
        var stateManagerSub = Substitute.For<IUserStateManager>();

        stateManagerSub.GetState(Arg.Any<long>()).Returns((UserState.None, null));

        var emptyCommandsList = new List<IBotCommand>();

        var handler = new UpdateHandler(emptyCommandsList, loggerSub, stateManagerSub);

        var update = new Update
        {
            Message = new Message
            {
                Chat = new Chat { Id = 12345 },
                Text = "/tbnk"
            }
        };

        await handler.HandleUpdateAsync(botClientSub, update, CancellationToken.None);

        await botClientSub.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req => req.Text.Contains("Неизвестная команда")),
            Arg.Any<CancellationToken>());

        stateManagerSub.Received(1).ClearState(12345);
    }
}