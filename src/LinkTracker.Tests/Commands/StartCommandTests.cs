using System.Net;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Constants;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands;

public class StartCommandTests
{
    private readonly ITelegramBotClient _botClientMock;
    private readonly StartCommand _command;
    private readonly IScrapperClient _scrapperClientMock;
    private readonly IServiceScopeFactory _scopeFactoryMock;

    public StartCommandTests()
    {
        _botClientMock = Substitute.For<ITelegramBotClient>();
        _scrapperClientMock = Substitute.For<IScrapperClient>();
        var loggerMock = Substitute.For<ILogger<StartCommand>>();

        _scopeFactoryMock = Substitute.For<IServiceScopeFactory>();
        var scopeMock = Substitute.For<IServiceScope>();
        var serviceProviderMock = Substitute.For<IServiceProvider>();

        _scopeFactoryMock.CreateScope().Returns(scopeMock);
        scopeMock.ServiceProvider.Returns(serviceProviderMock);

        serviceProviderMock.GetService(typeof(IScrapperClient)).Returns(_scrapperClientMock);
        serviceProviderMock.GetService(typeof(ILogger<StartCommand>)).Returns(loggerMock);
        
        _command = new StartCommand(loggerMock, _scopeFactoryMock);
    }

    [Fact]
    public async Task StartCommand_ShouldSendWelcomeMessage()
    {
        var message = new Message { Chat = new Chat { Id = 12345 }, From = new User { FirstName = "Tim" }, Text = "/start" };

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);
        
        await Task.Delay(50);

        await _scrapperClientMock.Received(1).RegisterChatAsync(12345, Arg.Any<CancellationToken>());

        var expectedText = string.Format(ReplyMessages.StartWelcomeTemplate, "Tim");
        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req => req.Text == expectedText),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task StartCommand_ChatAlreadyExists_ShouldStillSendWelcome()
    {
        _scrapperClientMock.RegisterChatAsync(12345, Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new HttpRequestException("Чат уже существует", null, HttpStatusCode.Conflict)));

        var message = new Message { Chat = new Chat { Id = 12345 }, From = new User { FirstName = "Tim" }, Text = "/start" };

        await _command.ExecuteAsync(_botClientMock, message, CancellationToken.None);
        
        await Task.Delay(50);

        var expectedText = string.Format(ReplyMessages.StartWelcomeTemplate, "Tim");
        await _botClientMock.Received(1).SendRequest(
            Arg.Is<SendMessageRequest>(req => req.Text == expectedText),
            Arg.Any<CancellationToken>()
        );
    }
}