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
    public async Task TrackCommand_ValidUrlAndTags_ShouldSaveToRepository()
    {
        var validUrl = "https://github.com/user/repo";
        _stateManagerMock.GetState(_chatId).Returns((UserState.WaitingForTrackTags, validUrl));
        _repoMock.ExistsAsync(_chatId, validUrl, Arg.Any<CancellationToken>()).Returns(false);

        var message = new Message { Chat = new Chat { Id = _chatId }, Text = "работа, тест" };
        
        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);
        
        await _repoMock.Received(1).AddAsync(
            _chatId, 
            validUrl, 
            Arg.Is<List<string>>(tags => tags.Contains("работа") && tags.Contains("тест")), 
            Arg.Any<CancellationToken>());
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