using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Domain;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands;

public class ListCommandTests
{
    private readonly ITelegramBotClient _botClientMock;
    private readonly ILinkRepository _linkRepositoryMock;
    private readonly ILogger<ListCommand> _loggerMock;
    private readonly ListCommand _command;

    public ListCommandTests()
    {
        _botClientMock = Substitute.For<ITelegramBotClient>();
        _linkRepositoryMock = Substitute.For<ILinkRepository>();
        _loggerMock = Substitute.For<ILogger<ListCommand>>();

        _command = new ListCommand(_linkRepositoryMock, _loggerMock);
    }
    
    [Fact]
    public async Task ExecuteAsync_NoActiveSubscriptions_SendsEmptyListMessage()
    {
        var chatId = 123L;
        var message = new Message { Chat = new Chat { Id = chatId }, Text = "/list" };

        _linkRepositoryMock.GetByTelegramIdAsync(chatId, Arg.Any<CancellationToken>())
            .Returns(new List<TrackedLink>());

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req =>
                req.ChatId.Identifier == chatId &&
                req.Text.Contains("У вас пока нет отслеживаемых ссылок")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_HasActiveSubscriptions_SendsListOfLinks()
    {

        var chatId = 123L;
        var message = new Message { Chat = new Chat { Id = chatId }, Text = "/list" };

        var links = new List<TrackedLink>
        {
            new TrackedLink { Url = "https://github.com/test/repo1" },
            new TrackedLink { Url = "https://stackoverflow.com/questions/123" }
        };

        _linkRepositoryMock.GetByTelegramIdAsync(chatId, Arg.Any<CancellationToken>())
            .Returns(links);


        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);


        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req =>
                req.ChatId.Identifier == chatId &&
                req.Text.Contains("https://github.com/test/repo1") &&
                req.Text.Contains("https://stackoverflow.com/questions/123") &&
                req.Text.Contains("Все ссылки:")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_HasActiveSubscriptionsWithTag_SendsFilteredListOfLinks()
    {

        var chatId = 123L;

        var message = new Message { Chat = new Chat { Id = chatId }, Text = "/list work" };

        var links = new List<TrackedLink>
        {
            new TrackedLink { Url = "https://github.com/work/project", Tags = new List<string> { "work", "backend" } },
            new TrackedLink { Url = "https://youtube.com/funvideo", Tags = new List<string> { "fun" } }
        };

        _linkRepositoryMock.GetByTelegramIdAsync(chatId, Arg.Any<CancellationToken>())
            .Returns(links);


        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req =>
                req.ChatId.Identifier == chatId &&
                req.Text.Contains("https://github.com/work/project") &&
                !req.Text.Contains("https://youtube.com/funvideo") &&
                req.Text.Contains("Ссылки с тегом 'work':")),
            Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task ListCommand_HasActiveSubscriptions_ShouldReturnList()
    {
        var botClientSub = Substitute.For<ITelegramBotClient>();
        var repoSub = Substitute.For<ILinkRepository>();
        var loggerSub = Substitute.For<ILogger<ListCommand>>();
        
        var chatId = 12345L;
        var activeLinks = new List<TrackedLink>
        {
            new TrackedLink { Url = "https://github.com/user/repo1", Tags = new List<string>() },
            new TrackedLink { Url = "https://stackoverflow.com/questions/123", Tags = new List<string>() }
        };
        
        repoSub.GetByTelegramIdAsync(chatId, Arg.Any<CancellationToken>()).Returns(activeLinks);

        var command = new ListCommand(repoSub, loggerSub);
        var message = new Message { Chat = new Chat { Id = chatId }, Text = "/list" };
        
        await command.ExecuteAsync(botClientSub, message, CancellationToken.None);
        
        await botClientSub.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req => 
                req.Text.Contains("https://github.com/user/repo1") && 
                req.Text.Contains("https://stackoverflow.com/questions/123")),
            Arg.Any<CancellationToken>());
    }
    
    
    
}