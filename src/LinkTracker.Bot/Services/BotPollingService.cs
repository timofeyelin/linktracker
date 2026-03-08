using LinkTracker.Bot.Abstractions;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace LinkTracker.Bot.Services;

public class BotPollingService : BackgroundService
{
    private readonly ITelegramBotClient _botClient;
    private readonly IEnumerable<IBotCommand> _commands;
    private readonly ILogger<BotPollingService> _logger;

    private readonly UpdateHandler _updateHandler;

    public BotPollingService(
        ITelegramBotClient botClient, UpdateHandler updateHandler, ILogger<BotPollingService> logger, IEnumerable<IBotCommand> commands)
    {
        _botClient = botClient;
        _updateHandler = updateHandler;
        _logger = logger;
        _commands = commands;
    }


    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("BotPollingService запущен. Настраиваем меню.");


        try
        {
            var botCommands = GetTelegramBotCommands();

            await _botClient.SetMyCommands(botCommands, cancellationToken: stoppingToken);
            _logger.LogInformation("Меню команд успешно обновлено");
        }
        catch (ApiRequestException ex)
        {
            _logger.LogError(ex, "Ошибка API Telegram при обновлении меню. Код: {ErrorCode}", ex.ErrorCode);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Сетевая ошибка при попытке обновить меню команд");
        }

        _logger.LogInformation("Бот начинает слушать сообщения...");
        var receiverOptions = new ReceiverOptions { AllowedUpdates = [UpdateType.Message] };

        await _botClient.ReceiveAsync(
            _updateHandler,
            receiverOptions,
            stoppingToken
        );
    }

    private List<BotCommand> GetTelegramBotCommands()
    {
        return _commands
            .DistinctBy(c => c.Command)
            .Select(c => new BotCommand { Command = c.Command.Replace("/", ""), Description = c.Description })
            .ToList();
    }
}