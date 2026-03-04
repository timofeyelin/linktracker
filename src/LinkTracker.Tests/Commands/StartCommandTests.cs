using NSubstitute;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Domain;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Commands;

public class StartCommandTests
{
    [Fact]
    public async Task StartCommand_ShouldRegisterUser_AndSendWelcomeMessage()
    {
        var botClientSub = Substitute.For<ITelegramBotClient>();
        var userRepoSub = Substitute.For<IUserRepository>();
        var loggerSub = Substitute.For<ILogger<StartCommand>>();

        var startCommand = new StartCommand(userRepoSub, loggerSub);

        var message = new Message
        {
            Chat = new Chat { Id = 12345 },
            From = new User { Id = 12345, FirstName = "Tim" },
            Text = "/start"
        };

        await startCommand.ExecuteAsync(botClientSub, message, CancellationToken.None);

        await userRepoSub.Received(1).AddAsync(
            Arg.Is<AppUser>(u => u.TelegramId == 12345 && u.FirstName == "Tim"),
            Arg.Any<CancellationToken>());


        await botClientSub.Received(1).SendRequest<Message>(
            Arg.Is<SendMessageRequest>(req => req.Text.Contains("Привет")),
            Arg.Any<CancellationToken>()
        );
    }
}