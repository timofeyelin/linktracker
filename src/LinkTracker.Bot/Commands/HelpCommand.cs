using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class HelpCommand(ICommandProvider commandProvider) : IBotCommand
{
    public string Command => "/help";
    public string Description => "Показать список доступных команд";
    public UserState[] HandledStates { get; }


    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var commands = commandProvider.GetAvailableCommands();

        var commandLines = commands
            .DistinctBy(c => c.Command)
            .Select(c => $"{c.Command} — {c.Description}");

        var text = ReplyMessages.HelpHeader + string.Join("\n", commandLines);

        await botClient.SendMessage(
            message.Chat.Id,
            text,
            cancellationToken: cancellationToken);
    }
}