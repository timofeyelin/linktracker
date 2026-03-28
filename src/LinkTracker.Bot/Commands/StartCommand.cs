using System.Net;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class StartCommand(
    ILogger<StartCommand> logger, 
    IServiceScopeFactory scopeFactory) : IBotCommand
{
    public string Command => "/start";
    public string Description => "Запуск бота";
    public UserState[] HandledStates { get; } = Array.Empty<UserState>();

    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var chatId = message.Chat.Id;
        
        var welcomeText = string.Format(ReplyMessages.StartWelcomeTemplate, message.From?.FirstName);
        await botClient.SendMessage(chatId, welcomeText, cancellationToken: cancellationToken);
        
        _ = Task.Run(async () =>
        {
            using var scope = scopeFactory.CreateScope();
            var scrapperClient = scope.ServiceProvider.GetRequiredService<IScrapperClient>();
            var scopedLogger = scope.ServiceProvider.GetRequiredService<ILogger<StartCommand>>();

            try
            {
                await scrapperClient.RegisterChatAsync(chatId, CancellationToken.None);
                scopedLogger.LogInformation("Чат {ChatId} успешно зарегистрирован", chatId);
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
            {
                scopedLogger.LogInformation("Чат {ChatId} уже был зарегистрирован", chatId);
            }
            catch (Exception ex)
            {
                scopedLogger.LogError(ex, "Критическая ошибка регистрации {ChatId}", chatId);
                await botClient.SendMessage(chatId, "Произошла техническая ошибка на сервере. Пожалуйста, нажмите /start чуть позже.", cancellationToken: CancellationToken.None);
            }
        });
    }
}