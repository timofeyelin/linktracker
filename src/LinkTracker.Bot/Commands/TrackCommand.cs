using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class TrackCommand(
    IUserStateManager stateManager,
    IEnumerable<IStateHandler> stateHandlers) : IBotCommand
{
    public string Command => "/track";
    public string Description => "Начать отслеживание ссылки";

    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var text = message.Text ?? string.Empty;
        var chatId = message.Chat.Id;
        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length > 1)
        {
            stateManager.SetState(chatId, UserState.WaitingForTrackUrl);

            var handler = stateHandlers.FirstOrDefault(h => h.HandledState == UserState.WaitingForTrackUrl);
            if (handler != null)
            {
                var urlMessage = new Message { Chat = message.Chat, Text = parts[1] };

                await handler.HandleAsync(botClient, urlMessage, cancellationToken);
                return;
            }
        }

        stateManager.SetState(chatId, UserState.WaitingForTrackUrl);
        await botClient.SendMessage(chatId, ReplyMessages.TrackEnterUrl, cancellationToken: cancellationToken);
    }
}