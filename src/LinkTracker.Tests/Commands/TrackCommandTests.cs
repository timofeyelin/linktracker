using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.Domain;
using LinkTracker.Bot.DTOs;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands;

public class TrackCommandTests
{
    private readonly ITelegramBotClient _botClientMock;
    private readonly long _chatId = 12345L;
    private readonly TrackCommand _command;
    private readonly IScrapperClient _scrapperClientMock;
    private readonly IUserStateManager _stateManagerMock;

    public TrackCommandTests()
    {
        _botClientMock = Substitute.For<ITelegramBotClient>();
        _scrapperClientMock = Substitute.For<IScrapperClient>();
        _stateManagerMock = Substitute.For<IUserStateManager>();

        var loggerMock = Substitute.For<ILogger<TrackCommand>>();

        _command = new TrackCommand(_scrapperClientMock, loggerMock, _stateManagerMock);
    }

    [Fact]
    public async Task TrackCommand_ValidFlow_ShouldSaveEverything()
    {
        var url = "https://github.com/user/repo";

        _stateManagerMock.GetState(_chatId).Returns(UserState.WaitingForTrackFilters);

        var mockStateData = new TrackCommand.TrackStateData(url, new List<string> { "work", "dev" });
        _stateManagerMock.GetState<TrackCommand.TrackStateData>(_chatId)
            .Returns((UserState.WaitingForTrackFilters, mockStateData));

        _scrapperClientMock.AddLinkAsync(_chatId, Arg.Any<AddLinkRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LinkResponse { Id = 1, Url = url, Tags = new List<string> { "work", "dev" }, Filters = new List<string> { "pulls" } });

        var message = new Message { Chat = new Chat { Id = _chatId }, Text = "pulls" };

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        await _scrapperClientMock.Received(1).AddLinkAsync(
            _chatId,
            Arg.Is<AddLinkRequest>(r => r.Link == url),
            Arg.Any<CancellationToken>());

        _stateManagerMock.Received(1).ClearState(_chatId);
    }

    [Fact]
    public async Task TrackCommand_InvalidUrl_ShouldNotifyUser()
    {
        _stateManagerMock.GetState(_chatId).Returns(UserState.WaitingForTrackUrl);
        var message = new Message { Chat = new Chat { Id = _chatId }, Text = "tbank://github.com/user/repo" };

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req => req.Text != null && req.Text.Contains(ReplyMessages.TrackInvalidUrlFormat)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TrackCommand_DuplicateUrl_ShouldNotifyAlreadyTracked()
    {
        var duplicateUrl = "https://github.com/user/repo";
        _stateManagerMock.GetState(_chatId).Returns(UserState.WaitingForTrackUrl);

        _scrapperClientMock.GetLinksAsync(_chatId, null, Arg.Any<CancellationToken>())
            .Returns(new ListLinksResponse { Links = new List<LinkResponse> { new() { Id = 1, Url = duplicateUrl } }, Size = 1 });

        var message = new Message { Chat = new Chat { Id = _chatId }, Text = duplicateUrl };

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req => req.Text != null && req.Text.Contains(ReplyMessages.TrackLinkAlreadyTracked)),
            Arg.Any<CancellationToken>());
    }
}