using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class CancelCommand(IUserStateManager stateManager) : IBotCommand
{
    public string Command => "/cancel";
    public string Description => "Отменить текущее действие";
    public UserState[] HandledStates => Array.Empty<UserState>();

    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var chatId = message.Chat.Id;

        stateManager.ClearState(chatId);

        await botClient.SendMessage(
            chatId,
            ReplyMessages.CancelSuccess,
            cancellationToken: cancellationToken);
    }
}