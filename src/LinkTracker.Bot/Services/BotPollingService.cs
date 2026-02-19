using LinkTracker.Bot.Abstractions;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Services;

public class BotPollingService:BackgroundService
{
    private readonly ITelegramBotClient _botClient;
    private readonly UpdateHandler _updateHandler;
    private readonly ILogger<BotPollingService> _logger;
    private readonly IEnumerable<IBotCommand> _commands;
    public BotPollingService(
        ITelegramBotClient botClient, UpdateHandler updateHandler,  ILogger<BotPollingService> logger,  IEnumerable<IBotCommand> commands)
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
            var botCommands = _commands.Select(c => new BotCommand
            {
                Command = c.Command.Replace("/", ""), 
                Description = c.Description
            }).ToList();
            await _botClient.SetMyCommands(botCommands, cancellationToken: stoppingToken);
            _logger.LogInformation("Меню команд успешно обновлено в Telegram.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось обновить меню команд в Telegram");
        }
        
        _logger.LogInformation("Бот начинает слушать сообщения...");
        var receiverOptions = new ReceiverOptions
        {
        AllowedUpdates = []
        };
        await _botClient.ReceiveAsync(
            updateHandler: _updateHandler,
            receiverOptions: receiverOptions,
            cancellationToken: stoppingToken
            );
    }
}