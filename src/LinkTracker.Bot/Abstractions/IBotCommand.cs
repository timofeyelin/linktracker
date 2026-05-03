using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Abstractions;

public interface IBotCommand
{
    string Command { get; }
    string Description { get; }
    Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken);
}
