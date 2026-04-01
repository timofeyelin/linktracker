using System.Net;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Constants;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class StartCommand(
    ILogger<StartCommand> logger,
    IScrapperClient scrapperClient) : IBotCommand
{
    public string Command => "/start";
    public string Description => "Запуск бота";

    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var chatId = message.Chat.Id;

        var welcomeText = string.Format(ReplyMessages.StartWelcomeTemplate, message.From?.FirstName);
        await botClient.SendMessage(chatId, welcomeText, cancellationToken: cancellationToken);

        try
        {
            await scrapperClient.RegisterChatAsync(chatId, cancellationToken);
            logger.LogInformation("Чат {ChatId} успешно зарегистрирован", chatId);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            logger.LogInformation("Чат {ChatId} уже был зарегистрирован", chatId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Критическая ошибка регистрации {ChatId}", chatId);

            await botClient.SendMessage(chatId, "Произошла техническая ошибка при регистрации профиля.", cancellationToken: cancellationToken);
        }
    }
}