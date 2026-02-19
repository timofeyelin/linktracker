using Telegram.Bot;
using Telegram.Bot.Polling;

namespace LinkTracker.Bot.Services;

public class BotPollingService:BackgroundService
{
    private readonly ITelegramBotClient _botClient;
    private readonly UpdateHandler _updateHandler;
    

    public BotPollingService(
        ITelegramBotClient botClient,
        UpdateHandler updateHandler)
    {
        _botClient = botClient;
        _updateHandler = updateHandler;
    }

    
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    { 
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