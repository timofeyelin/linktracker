using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;
using LinkTracker.Bot.Services;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class HelpCommand : IBotCommand
{
    private readonly BotCommandsRegistry _registry;

    public HelpCommand(BotCommandsRegistry registry)
    {
        _registry = registry;
    }


    public string Command => "/help";
    public string Description => "Показать список доступных команд";
    public UserState[] HandledStates { get; }


    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var commandLines = _registry.CommandsInfo.Select(kvp => $"{kvp.Key} — {kvp.Value}");
        var text = "Доступные команды:\n" + string.Join("\n", commandLines);

        await botClient.SendMessage(
            message.Chat.Id,
            text,
            cancellationToken: cancellationToken);
    }
}