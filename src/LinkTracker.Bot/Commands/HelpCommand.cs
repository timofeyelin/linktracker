using LinkTracker.Bot.Abstractions;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class HelpCommand : IBotCommand
{
    public string Command => "/help";
    public string Description => "Показать список доступных команд";
    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        const string text = "Доступные команды:\n" +
                            "/start - Запустить бота (регистрация)\n" +
                            "/help - Показать доступные команды\n";
        await botClient.SendMessage(
            chatId: message.Chat.Id,
            text: text,
            cancellationToken: cancellationToken);
    }
}