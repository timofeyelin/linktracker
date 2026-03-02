using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class UntrackCommand : IBotCommand
{
    private readonly ILinkRepository _linkRepository;
    private readonly ILogger<UntrackCommand> _logger;
    private readonly IUserStateManager _stateManager;

    public UntrackCommand(ILinkRepository linkRepository, ILogger<UntrackCommand> logger, IUserStateManager stateManager)
    {
        _linkRepository = linkRepository;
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
        string? url = null;
        if (text.StartsWith("/"))
        {
            var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 1)
            {
                url = parts[1];
            }
        }
        else
        {
            url = text.Trim();
        }
        if (!string.IsNullOrEmpty(url))
        {
            _logger.LogInformation("Пользователь {ChatId} пытается удалить ссылку: {Url}", chatId, url);

            var isRemoved = await _linkRepository.RemoveAsync(chatId, url, cancellationToken);

            await botClient.SendMessage(
                chatId: chatId,
                text: isRemoved ? "Ссылка успешно удалена." : "Такой ссылки нет в вашем списке.",
                cancellationToken: cancellationToken);

            _stateManager.ClearState(chatId);
            return;
        }
        _stateManager.SetState(chatId, UserState.WaitingForUntrackUrl);
        await botClient.SendMessage(
            chatId: chatId,
            text: "Пришлите ссылку, которую нужно удалить:",
            cancellationToken: cancellationToken);
    }
}