using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Commands.Handlers;
using LinkTracker.Bot.Constants;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands.Handlers;

public class TrackUrlHandlerTests
{
    private readonly ITelegramBotClient _botClientMock;
    private readonly long _chatId = 12345L;
    private readonly TrackUrlHandler _handler;
    private readonly IScrapperClient _scrapperClientMock;
    private readonly IUserStateManager _stateManagerMock;

    public TrackUrlHandlerTests()
    {
        _botClientMock = Substitute.For<ITelegramBotClient>();
        _scrapperClientMock = Substitute.For<IScrapperClient>();
        _stateManagerMock = Substitute.For<IUserStateManager>();
        var loggerMock = Substitute.For<ILogger<TrackUrlHandler>>();

        _handler = new TrackUrlHandler(_scrapperClientMock, _stateManagerMock, loggerMock);
    }

    [Fact]
    public async Task HandleAsync_InvalidUrl_ShouldNotifyUser()
    {
        var message = new Message
        {
            Chat = new Chat { Id = _chatId },
            Text = "tbank://github.com/user/repo",
        };

        await _handler.HandleAsync(_botClientMock, message, CancellationToken.None);

        await _botClientMock.Received(1).SendRequest(Arg.Is<SendMessageRequest>(req => req.Text.Contains(ReplyMessages.TrackInvalidUrlFormat)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_UnsupportedHost_ShouldNotifyUserAndNotCallApi()
    {
        var unsupportedUrl = "https://google.com/search?q=test";
        var message = new Message
        {
            Chat = new Chat { Id = _chatId },
            Text = unsupportedUrl,
        };

        await _handler.HandleAsync(_botClientMock, message, CancellationToken.None);

        await _botClientMock.Received(1).SendRequest(Arg.Is<SendMessageRequest>(req => req.Text.Contains(ReplyMessages.TrackInvalidUrlFormat)), Arg.Any<CancellationToken>());

        await _scrapperClientMock.DidNotReceiveWithAnyArgs().AddLinkAsync(0, null!, CancellationToken.None);
        await _scrapperClientMock.DidNotReceiveWithAnyArgs().CheckLinkExistsAsync(0, null!, CancellationToken.None);
    }

    [Fact]
    public async Task HandleAsync_DuplicateUrl_ShouldNotifyAlreadyTrackedAndClearState()
    {
        var duplicateUrl = "https://github.com/user/repo";

        _scrapperClientMock.CheckLinkExistsAsync(_chatId, duplicateUrl, Arg.Any<CancellationToken>()).Returns(true);

        var message = new Message
        {
            Chat = new Chat { Id = _chatId },
            Text = duplicateUrl,
        };

        await _handler.HandleAsync(_botClientMock, message, CancellationToken.None);

        _stateManagerMock.Received(1).ClearState(_chatId);

        await _botClientMock.Received(1).SendRequest(Arg.Is<SendMessageRequest>(req => req.Text.Contains(ReplyMessages.TrackLinkAlreadyTracked)), Arg.Any<CancellationToken>());
    }
}
