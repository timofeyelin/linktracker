using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;
using LinkTracker.Bot.Services;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class HelpCommand : IBotCommand
{
    private readonly ICommandProvider _commandProvider;

    public HelpCommand(ICommandProvider commandProvider)
    {
        _commandProvider = commandProvider;
    }


    public string Command => "/help";
    public string Description => "Показать список доступных команд";
    public UserState[] HandledStates { get; }


    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var commands = _commandProvider.GetAvailableCommands();

        var commandLines = commands
            .DistinctBy(c => c.Command)
            .Select(c => $"{c.Command} — {c.Description}");

        var text = "Доступные команды:\n" + string.Join("\n", commandLines);

        await botClient.SendMessage(
            message.Chat.Id,
            text,
            cancellationToken: cancellationToken);
    }
}