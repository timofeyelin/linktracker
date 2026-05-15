using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Abstractions;

public interface IStateHandler
{
    UserState HandledState { get; }
    Task HandleAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken);
}
