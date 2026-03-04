using NSubstitute;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Domain;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands;

public class HelpCommandTests
{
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
}