using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;
using LinkTracker.Bot.DTOs;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class UntrackCommand : IBotCommand
{
    private readonly ILogger<UntrackCommand> _logger;
    private readonly IScrapperClient _scrapperClient;
    private readonly IUserStateManager _stateManager;

    public UntrackCommand(IScrapperClient scrapperClient, ILogger<UntrackCommand> logger, IUserStateManager stateManager)
    {
        _scrapperClient = scrapperClient;
        _logger = logger;
        _stateManager = stateManager;
    }

    public string Command => "/untrack";
    public string Description => "Прекратить отслеживание ссылки";
    public UserState[] HandledStates => new[] { UserState.WaitingForUntrackUrl };

    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var text = message.Text ?? string.Empty;
        var chatId = message.Chat.Id;
        var url = text.StartsWith("/") && text.Split(' ').Length > 1 ? text.Split(' ')[1] : text.StartsWith("/") ? null : text.Trim();

        if (!string.IsNullOrEmpty(url))
        {
            try
            {
                var request = new RemoveLinkRequest { Link = url };
                await _scrapperClient.RemoveLinkAsync(chatId, request, cancellationToken);

                _logger.LogInformation("Пользователь {ChatId} удалил ссылку {Url}", chatId, url);
                await botClient.SendMessage(chatId, "Ссылка успешно удалена.", cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось удалить ссылку {Url} для пользователя {ChatId}", url, chatId);
                await botClient.SendMessage(chatId, "Такой ссылки нет в вашем списке или произошла ошибка.", cancellationToken: cancellationToken);
            }

            _stateManager.ClearState(chatId);
            return;
        }

        _logger.LogInformation("Пользователь {ChatId} инициировал /untrack, ожидаем ссылку", chatId);
        _stateManager.SetState(chatId, UserState.WaitingForUntrackUrl);
        await botClient.SendMessage(chatId, "Пришлите ссылку, которую нужно удалить:", cancellationToken: cancellationToken);
    }
}