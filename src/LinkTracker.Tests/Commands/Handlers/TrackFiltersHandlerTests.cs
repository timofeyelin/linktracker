using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Commands.Handlers;
using LinkTracker.Bot.Domain;
using LinkTracker.Bot.DTOs;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands.Handlers;

public class TrackFiltersHandlerTests
{
    private readonly ITelegramBotClient _botClientMock;
    private readonly long _chatId = 12345L;
    private readonly TrackFiltersHandler _handler;
    private readonly IScrapperClient _scrapperClientMock;
    private readonly IUserStateManager _stateManagerMock;

    public TrackFiltersHandlerTests()
    {
        _botClientMock = Substitute.For<ITelegramBotClient>();
        _scrapperClientMock = Substitute.For<IScrapperClient>();
        _stateManagerMock = Substitute.For<IUserStateManager>();
        var loggerMock = Substitute.For<ILogger<TrackFiltersHandler>>();

        _handler = new TrackFiltersHandler(_scrapperClientMock, loggerMock, _stateManagerMock);
    }

    [Fact]
    public async Task HandleAsync_ValidFlow_ShouldSaveEverythingAndClearState()
    {
        var url = "https://github.com/user/repo";
        var mockStateData = new TrackStateData(url, new List<string> { "work", "dev" });

        _stateManagerMock.GetState<TrackStateData>(_chatId)
            .Returns((UserState.WaitingForTrackFilters, mockStateData));

        var message = new Message { Chat = new Chat { Id = _chatId }, Text = "pulls" };

        await _handler.HandleAsync(_botClientMock, message, CancellationToken.None);

        await _scrapperClientMock.Received(1).AddLinkAsync(
            _chatId,
            Arg.Is<AddLinkRequest>(r => r.Link == url && r.Tags.Contains("work") && r.Filters.Contains("pulls")),
            Arg.Any<CancellationToken>());

        _stateManagerMock.Received(1).ClearState(_chatId);
    }
}