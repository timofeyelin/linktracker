using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Services;
using NSubstitute;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands;

public class HelpCommandTests
{
    private readonly ITelegramBotClient _botClientMock;
    private readonly HelpCommand _helpCommand;
    private readonly BotCommandsRegistry _registry;

    public HelpCommandTests()
    {
        _botClientMock = Substitute.For<ITelegramBotClient>();

        _registry = new BotCommandsRegistry();

        _registry.CommandsInfo.Add("/start", "Запуск бота");
        _registry.CommandsInfo.Add("/help", "Показать список доступных команд");

        _helpCommand = new HelpCommand(_registry);
    }

    [Fact]
    public async Task HelpCommand_ShouldSendListOfCommands()
    {
        var message = new Message { Chat = new Chat { Id = 12345 }, Text = "/help" };

        await _helpCommand.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req =>
                req.Text != null &&
                req.Text.Contains("/start") &&
                req.Text.Contains("Запуск бота") &&
                req.Text.Contains("/help") &&
                req.Text.Contains("Показать список доступных команд")),
            Arg.Any<CancellationToken>()
        );
    }
}