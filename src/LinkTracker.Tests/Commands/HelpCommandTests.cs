using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Constants;
using NSubstitute;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands;

public class HelpCommandTests
{
    private readonly ITelegramBotClient _botClientMock;
    private readonly ICommandProvider _commandProviderMock;
    private readonly HelpCommand _helpCommand;

    public HelpCommandTests()
    {
        _botClientMock = Substitute.For<ITelegramBotClient>();
        _commandProviderMock = Substitute.For<ICommandProvider>();

        var startCommandMock = Substitute.For<IBotCommand>();
        startCommandMock.Command.Returns("/start");
        startCommandMock.Description.Returns("Запуск бота");

        var helpCommandMock = Substitute.For<IBotCommand>();
        helpCommandMock.Command.Returns("/help");
        helpCommandMock.Description.Returns("Показать список доступных команд");

        _commandProviderMock.GetAvailableCommands()
            .Returns(new[] { startCommandMock, helpCommandMock });

        _helpCommand = new HelpCommand(_commandProviderMock);
    }

    [Fact]
    public async Task HelpCommand_ShouldSendListOfCommands()
    {
        var message = new Message { Chat = new Chat { Id = 12345 }, Text = "/help" };

        await _helpCommand.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req =>
                req.Text != null &&
                req.Text.Contains(ReplyMessages.HelpHeader) &&
                req.Text.Contains("/start") &&
                req.Text.Contains("Запуск бота") &&
                req.Text.Contains("/help") &&
                req.Text.Contains("Показать список доступных команд")),
            Arg.Any<CancellationToken>()
        );
    }
}