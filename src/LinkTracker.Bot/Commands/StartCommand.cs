using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class StartCommand : IBotCommand
{
    private readonly ILogger<StartCommand> _logger;

    public StartCommand(ILogger<StartCommand> logger)
    {
        _logger = logger;
    }

    public string Command => "/start";
    public string Description => "Запуск бота";
    public UserState[] HandledStates { get; }

    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var chatId = message.Chat.Id;
        _logger.LogInformation("Пользователь {ChatId} запустил команду /start", chatId);

        await botClient.SendMessage(
            chatId,
            $"Привет, {message.From?.FirstName}! Я помогу тебе отслеживать обновления по ссылкам. Введи /help для списка команд.",
            cancellationToken: cancellationToken);
    }
}