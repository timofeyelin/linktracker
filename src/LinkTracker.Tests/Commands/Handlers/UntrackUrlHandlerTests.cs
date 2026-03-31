using System.Net;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Commands.Handlers;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.DTOs;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands.Handlers;

public class UntrackUrlHandlerTests
{
    private readonly ITelegramBotClient _botClientMock;
    private readonly long _chatId = 12345L;
    private readonly UntrackUrlHandler _handler;
    private readonly IScrapperClient _scrapperClientMock;
    private readonly IUserStateManager _stateManagerMock;

    public UntrackUrlHandlerTests()
    {
        _botClientMock = Substitute.For<ITelegramBotClient>();
        _scrapperClientMock = Substitute.For<IScrapperClient>();
        _stateManagerMock = Substitute.For<IUserStateManager>();
        var loggerMock = Substitute.For<ILogger<UntrackUrlHandler>>();

        _handler = new UntrackUrlHandler(_scrapperClientMock, loggerMock, _stateManagerMock);
    }

    [Fact]
    public async Task HandleAsync_ValidUrlProvided_ShouldRemoveLinkAndClearState()
    {
        var url = "https://github.com/test/repo";
        var message = new Message { Chat = new Chat { Id = _chatId }, Text = url };

        await _handler.HandleAsync(_botClientMock, message, CancellationToken.None);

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
    public async Task HandleAsync_LinkNotFound_ShouldNotifyNotFoundMessage()
    {
        var url = "https://github.com/test/not-found-repo";
        var message = new Message { Chat = new Chat { Id = _chatId }, Text = url };

        _scrapperClientMock.RemoveLinkAsync(_chatId, Arg.Any<RemoveLinkRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Not found", null, HttpStatusCode.NotFound));

        await _handler.HandleAsync(_botClientMock, message, CancellationToken.None);

        _stateManagerMock.Received(1).ClearState(_chatId);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req =>
                req.ChatId.Identifier == _chatId &&
                req.Text.Contains(ReplyMessages.UntrackNotFound)),
            Arg.Any<CancellationToken>());
    }
    
    [Fact]
    public async Task HandleAsync_ServerError_ShouldHandleExceptionAndNotifyUser()
    {
        var url = "https://github.com/test/error-repo";
        var message = new Message { Chat = new Chat { Id = _chatId }, Text = url };

        _scrapperClientMock.RemoveLinkAsync(_chatId, Arg.Any<RemoveLinkRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception("Internal Server Error"));

        await _handler.HandleAsync(_botClientMock, message, CancellationToken.None);

        _stateManagerMock.Received(1).ClearState(_chatId);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req =>
                req.ChatId.Identifier == _chatId &&
                req.Text.Contains(ReplyMessages.UntrackServerError)),
            Arg.Any<CancellationToken>());
    }
}