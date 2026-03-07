using LinkTracker.Bot.Abstractions;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Services;

public class BotPollingService : BackgroundService
{
    private readonly ITelegramBotClient _botClient;
    private readonly IEnumerable<IBotCommand> _commands;
    private readonly ILogger<BotPollingService> _logger;
    private readonly BotCommandsRegistry _registry;
    private readonly UpdateHandler _updateHandler;

    public BotPollingService(
        ITelegramBotClient botClient, UpdateHandler updateHandler, ILogger<BotPollingService> logger, IEnumerable<IBotCommand> commands, BotCommandsRegistry registry)
    {
        _botClient = botClient;
        _updateHandler = updateHandler;
        _logger = logger;
        _commands = commands;
        _registry = registry;
    }


    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("BotPollingService запущен. Настраиваем меню.");

        foreach (var cmd in _commands)
        {
            _registry.CommandsInfo[cmd.Command] = cmd.Description;
        }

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
        var receiverOptions = new ReceiverOptions { AllowedUpdates = [] };

        await _botClient.ReceiveAsync(
            _updateHandler,
            receiverOptions,
            stoppingToken
        );
    }

    private List<BotCommand> GetTelegramBotCommands()
    {
        return _commands.Select(c => new BotCommand { Command = c.Command.Replace("/", ""), Description = c.Description }).ToList();
    }
}