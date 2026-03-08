using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class CancelCommand : IBotCommand
{
    private readonly IUserStateManager _stateManager;

    public CancelCommand(IUserStateManager stateManager)
    {
        _stateManager = stateManager;
    }

    public string Command => "/cancel";
    public string Description => "Отменить текущее действие";
    public UserState[] HandledStates => Array.Empty<UserState>();

    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var chatId = message.Chat.Id;
        
        _stateManager.ClearState(chatId);

        await botClient.SendMessage(
            chatId,
            "Действие отменено.",
            cancellationToken: cancellationToken);
    }
}