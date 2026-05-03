using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.Domain;
using NSubstitute;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands;

public class UntrackCommandTests
{
    private readonly ITelegramBotClient _botClientMock;
    private readonly long _chatId = 12345L;
    private readonly UntrackCommand _command;
    private readonly IStateHandler _stateHandlerMock;
    private readonly IUserStateManager _stateManagerMock;

    public UntrackCommandTests()
    {
        _botClientMock = Substitute.For<ITelegramBotClient>();
        _stateManagerMock = Substitute.For<IUserStateManager>();
        _stateHandlerMock = Substitute.For<IStateHandler>();

        _stateHandlerMock.HandledState.Returns(UserState.WaitingForUntrackUrl);

        var handlers = new List<IStateHandler> { _stateHandlerMock };

        _command = new UntrackCommand(_stateManagerMock, handlers);
    }

    [Fact]
    public async Task ExecuteAsync_NoUrlProvided_ShouldPromptForUrlAndSetState()
    {
        var message = new Message
        {
            Chat = new Chat { Id = _chatId },
            Text = "/untrack",
        };

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        _stateManagerMock.Received(1).SetState(_chatId, UserState.WaitingForUntrackUrl);

        await _botClientMock.Received(1).SendRequest(Arg.Is<SendMessageRequest>(req => req.ChatId.Identifier == _chatId && req.Text.Contains(ReplyMessages.UntrackEnterUrl)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_UrlProvidedWithCommand_ShouldPassToHandler()
    {
        var url = "https://github.com/test/repo";
        var message = new Message
        {
            Chat = new Chat { Id = _chatId },
            Text = $"/untrack {url}",
        };

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        _stateManagerMock.Received(1).SetState(_chatId, UserState.WaitingForUntrackUrl);

        await _stateHandlerMock.Received(1).HandleAsync(_botClientMock, Arg.Is<Message>(m => m.Text == url && m.Chat.Id == _chatId), Arg.Any<CancellationToken>());
    }
}
