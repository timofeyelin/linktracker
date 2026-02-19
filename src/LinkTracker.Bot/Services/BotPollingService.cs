using Telegram.Bot;
using Telegram.Bot.Polling;

namespace LinkTracker.Bot.Services;

public class BotPollingService:BackgroundService
{
    private readonly ITelegramBotClient _botClient;
    private readonly UpdateHandler _updateHandler;
    private readonly ILogger<BotPollingService> _logger;

    public BotPollingService(
        ITelegramBotClient botClient, UpdateHandler updateHandler,  ILogger<BotPollingService> logger)
    {
        _botClient = botClient;
        _updateHandler = updateHandler;
        _logger = logger;
    }

    
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    { 
        _logger.LogInformation("BotPollingService запущен. Бот начинает слушать сообщения...");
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