using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.Domain;
using LinkTracker.Bot.DTOs;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands;

public class UntrackCommandTests
{
    private readonly ITelegramBotClient _botClientMock;
    private readonly long _chatId = 12345L;
    private readonly UntrackCommand _command;
    private readonly IScrapperClient _scrapperClientMock;
    private readonly IUserStateManager _stateManagerMock;

    public UntrackCommandTests()
    {
        _botClientMock = Substitute.For<ITelegramBotClient>();
        _scrapperClientMock = Substitute.For<IScrapperClient>();
        _stateManagerMock = Substitute.For<IUserStateManager>();
        var loggerMock = Substitute.For<ILogger<UntrackCommand>>();

        _command = new UntrackCommand(_scrapperClientMock, loggerMock, _stateManagerMock);
    }

    [Fact]
    public async Task ExecuteAsync_NoUrlProvided_ShouldPromptForUrlAndSetState()
    {
        var message = new Message { Chat = new Chat { Id = _chatId }, Text = "/untrack" };

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        _stateManagerMock.Received(1).SetState(_chatId, UserState.WaitingForUntrackUrl);
        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req =>
                req.ChatId.Identifier == _chatId &&
                req.Text.Contains(ReplyMessages.UntrackEnterUrl)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_ValidUrlProvided_ShouldRemoveLinkAndClearState()
    {
        var url = "https://github.com/test/repo";
        var message = new Message { Chat = new Chat { Id = _chatId }, Text = url };

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        await _scrapperClientMock.Received(1).RemoveLinkAsync(
            _chatId,
            Arg.Is<RemoveLinkRequest>(r => r.Link == url),
            Arg.Any<CancellationToken>());

        _stateManagerMock.Received(1).ClearState(_chatId);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req =>
                req.ChatId.Identifier == _chatId &&
                req.Text.Contains(ReplyMessages.UntrackSuccess)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_LinkNotFound_ShouldHandleExceptionAndNotifyUser()
    {
        var url = "https://github.com/test/not-found-repo";
        var message = new Message { Chat = new Chat { Id = _chatId }, Text = url };

        _scrapperClientMock.RemoveLinkAsync(_chatId, Arg.Any<RemoveLinkRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception("Link not found"));

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        _stateManagerMock.Received(1).ClearState(_chatId);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req =>
                req.ChatId.Identifier == _chatId &&
                req.Text.Contains(ReplyMessages.UntrackNotFoundOrError)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_UrlProvidedWithCommand_ShouldRemoveLinkAndClearState()
    {
        var url = "https://github.com/test/repo";
        var message = new Message { Chat = new Chat { Id = _chatId }, Text = $"/untrack {url}" };

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        await _scrapperClientMock.Received(1).RemoveLinkAsync(
            _chatId,
            Arg.Is<RemoveLinkRequest>(r => r.Link == url),
            Arg.Any<CancellationToken>());

        _stateManagerMock.Received(1).ClearState(_chatId);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req =>
                req.ChatId.Identifier == _chatId &&
                req.Text.Contains(ReplyMessages.UntrackSuccess)),
            Arg.Any<CancellationToken>());
    }
}