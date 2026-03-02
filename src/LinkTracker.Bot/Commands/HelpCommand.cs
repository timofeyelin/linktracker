using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class HelpCommand : IBotCommand
{
    public string Command => "/help";
    public string Description => "Показать список доступных команд";
    public UserState[] HandledStates => Array.Empty<UserState>();
    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        const string text = "Доступные команды:\n" +
                            "/start - Запустить бота\n" +
                            "/help - Показать список команд\n" +
                            "/track - Начать отслеживание\n" +
                            "/untrack - Удалить ссылку\n" +
                            "/list - Мои ссылки\n" +
                            "/cancel - Отмена";
        await botClient.SendMessage(
            chatId: message.Chat.Id,
            text: text,
            cancellationToken: cancellationToken);
    }
}