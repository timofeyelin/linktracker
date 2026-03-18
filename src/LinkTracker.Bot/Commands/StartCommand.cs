using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class StartCommand(ILogger<StartCommand> logger, IScrapperClient scrapperClient) : IBotCommand
{
    public string Command => "/start";
    public string Description => "Запуск бота";
    public UserState[] HandledStates { get; }

    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var chatId = message.Chat.Id;
        logger.LogInformation("Пользователь {ChatId} запустил команду /start", chatId);
        try
        {
            await scrapperClient.RegisterChatAsync(chatId, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось зарегистрировать чат {ChatId} (возможно, уже существует)", chatId);
        }

        await botClient.SendMessage(
            chatId,
            $"Привет, {message.From?.FirstName}! Я помогу тебе отслеживать обновления по ссылкам. Введи /help для списка команд.",
            cancellationToken: cancellationToken);
    }
}