using LinkTracker.Bot.Abstractions;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace LinkTracker.Bot.Services;

public class BotPollingService(ITelegramBotClient botClient, UpdateHandler updateHandler, ILogger<BotPollingService> logger, IEnumerable<IBotCommand> commands)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("BotPollingService запущен. Настраиваем меню.");


        try
        {
            var botCommands = GetTelegramBotCommands();

            await botClient.SetMyCommands(botCommands, cancellationToken: stoppingToken);
            logger.LogInformation("Меню команд успешно обновлено");
        }
        catch (ApiRequestException ex)
        {
            logger.LogError(ex, "Ошибка API Telegram при обновлении меню. Код: {ErrorCode}", ex.ErrorCode);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Сетевая ошибка при попытке обновить меню команд");
        }

        logger.LogInformation("Бот начинает слушать сообщения...");
        var receiverOptions = new ReceiverOptions { AllowedUpdates = [UpdateType.Message] };

        await botClient.ReceiveAsync(
            updateHandler,
            receiverOptions,
            stoppingToken
        );
    }

    private List<BotCommand> GetTelegramBotCommands()
    {
        return commands
            .DistinctBy(c => c.Command)
            .Select(c => new BotCommand { Command = c.Command.Replace("/", ""), Description = c.Description })
            .ToList();
    }
}