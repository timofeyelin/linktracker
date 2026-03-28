using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.DTOs;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands;

public class ListCommandTests
{
    private readonly ITelegramBotClient _botClientMock;
    private readonly ListCommand _command;
    private readonly ILogger<ListCommand> _loggerMock;
    private readonly IScrapperClient _scrapperClientMock;

    public ListCommandTests()
    {
        _botClientMock = Substitute.For<ITelegramBotClient>();
        _loggerMock = Substitute.For<ILogger<ListCommand>>();
        _scrapperClientMock = Substitute.For<IScrapperClient>();

        _command = new ListCommand(_scrapperClientMock, _loggerMock);
    }

    [Fact]
    public async Task ExecuteAsync_NoActiveSubscriptions_SendsEmptyListMessage()
    {
        var chatId = 123L;
        var message = new Message { Chat = new Chat { Id = chatId }, Text = "/list" };
        
        _scrapperClientMock.GetLinksAsync(chatId, Arg.Any<string[]?>(), Arg.Any<CancellationToken>())
            .Returns(new ListLinksResponse { Links = new List<LinkResponse>() });

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req =>
                req.ChatId.Identifier == chatId &&
                req.Text.Contains(ReplyMessages.ListEmpty)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_HasActiveSubscriptions_SendsListOfLinks()
    {
        var chatId = 123L;
        var message = new Message { Chat = new Chat { Id = chatId }, Text = "/list" };

        var links = new List<LinkResponse> { new() { Url = "https://github.com/test/repo1" }, new() { Url = "https://stackoverflow.com/questions/123" } };
        
        _scrapperClientMock.GetLinksAsync(chatId, Arg.Any<string[]?>(), Arg.Any<CancellationToken>())
            .Returns(new ListLinksResponse { Links = links });

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req =>
                req.ChatId.Identifier == chatId &&
                req.Text.Contains("https://github.com/test/repo1") &&
                req.Text.Contains("https://stackoverflow.com/questions/123") &&
                req.Text.Contains(ReplyMessages.ListAllLinksHeader)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_HasActiveSubscriptionsWithTag_SendsFilteredListOfLinks()
    {
        var chatId = 123L;
        var message = new Message { Chat = new Chat { Id = chatId }, Text = "/list work" };
        
        var links = new List<LinkResponse> { new() { Url = "https://github.com/work/project", Tags = new List<string> { "work", "backend" } } };
        
        _scrapperClientMock.GetLinksAsync(chatId, Arg.Is<string[]>(tags => tags != null && tags.Contains("work")), Arg.Any<CancellationToken>())
            .Returns(new ListLinksResponse { Links = links });

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);

        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req =>
                req.ChatId.Identifier == chatId &&
                req.Text.Contains("https://github.com/work/project") &&
                req.Text.Contains(string.Format(ReplyMessages.ListTagLinksHeaderTemplate, "work"))),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ListCommand_HasActiveSubscriptions_ShouldReturnList()
    {
        var botClientSub = Substitute.For<ITelegramBotClient>();
        var scrapperSub = Substitute.For<IScrapperClient>();
        var loggerSub = Substitute.For<ILogger<ListCommand>>();

        var chatId = 12345L;
        var activeLinks = new List<LinkResponse> { new() { Url = "https://github.com/user/repo1", Tags = new List<string>() }, new() { Url = "https://stackoverflow.com/questions/123", Tags = new List<string>() } };
        
        scrapperSub.GetLinksAsync(chatId, Arg.Any<string[]?>(), Arg.Any<CancellationToken>())
            .Returns(new ListLinksResponse { Links = activeLinks });

        var command = new ListCommand(scrapperSub, loggerSub);
        var message = new Message { Chat = new Chat { Id = chatId }, Text = "/list" };

        await command.ExecuteAsync(botClientSub, message, CancellationToken.None);

        await botClientSub.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req =>
                req.Text.Contains("https://github.com/user/repo1") &&
                req.Text.Contains("https://stackoverflow.com/questions/123") &&
                req.Text.Contains(ReplyMessages.ListAllLinksHeader)),
            Arg.Any<CancellationToken>());
    }
}