using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Domain;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands;

public class TrackCommandTests
{
    private readonly ITelegramBotClient _botClientMock;
    private readonly ILinkRepository _repoMock;
    private readonly IUserStateManager _stateManagerMock;
    private readonly TrackCommand _command;
    private readonly long _chatId = 12345L;

    public TrackCommandTests()
    {
        _botClientMock = Substitute.For<ITelegramBotClient>();
        _repoMock = Substitute.For<ILinkRepository>();
        _stateManagerMock = Substitute.For<IUserStateManager>();

        var loggerMock = Substitute.For<ILogger<TrackCommand>>();

        _command = new TrackCommand(_repoMock, loggerMock, _stateManagerMock);
    }

    [Fact]
    public async Task TrackCommand_ValidFlow_ShouldSaveEverything()
    {
        var url = "https://github.com/user/repo";
        var tags = "work,dev";
        _stateManagerMock.GetState(_chatId).Returns((UserState.WaitingForTrackFilters, $"{url}\n{tags}"));

        var message = new Message { Chat = new Chat { Id = _chatId }, Text = "pulls" };

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        await _repoMock.Received(1).AddAsync(
            _chatId,
            url,
            Arg.Is<List<string>>(t => t.Contains("work") && t.SequenceEqual(new[] { "work", "dev" })),
            Arg.Is<List<string>>(f => f.Contains("pulls")),
            Arg.Any<CancellationToken>());

        _stateManagerMock.Received(1).ClearState(_chatId);
    }

    [Fact]
    public async Task TrackCommand_InvalidUrl_ShouldNotifyUser()
    {
        _stateManagerMock.GetState(_chatId).Returns((UserState.WaitingForTrackUrl, null));
        var message = new Message { Chat = new Chat { Id = _chatId }, Text = "tbank://github.com/user/repo" };

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req => req.Text != null && req.Text.ToLower().Contains("некорректн")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TrackCommand_DuplicateUrl_ShouldNotifyAlreadyTracked()
    {
        var duplicateUrl = "https://github.com/user/repo";
        _stateManagerMock.GetState(_chatId).Returns((UserState.WaitingForTrackUrl, null));
        _repoMock.ExistsAsync(_chatId, duplicateUrl, Arg.Any<CancellationToken>()).Returns(true);

        var message = new Message { Chat = new Chat { Id = _chatId }, Text = duplicateUrl };

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req => req.Text != null && req.Text.ToLower().Contains("уже отслеживается")),
            Arg.Any<CancellationToken>());
    }
}