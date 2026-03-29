using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands.Handlers;

public class TrackTagsHandler(
    IUserStateManager stateManager,
    ILogger<TrackTagsHandler> logger) : IStateHandler
{
    public UserState HandledState => UserState.WaitingForTrackTags;

    public async Task HandleAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var chatId = message.Chat.Id;
        var text = message.Text?.Trim() ?? string.Empty;

        var state = stateManager.GetState<string>(chatId);
        var url = state.Data!;

        var tags = text == "/skip"
            ? new List<string>()
            : text.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(t => t.Trim())
                .ToList();

        if (tags.Count == 0)
        {
            logger.LogInformation("Пользователь {ChatId} пропустил ввод тегов для ссылки {Url}", chatId, url);
        }
        else
        {
            logger.LogInformation("Пользователь {ChatId} добавил {Count} тегов для ссылки {Url}", chatId, tags.Count, url);
        }

        var nextData = new TrackStateData(url, tags);

        stateManager.SetState(chatId, UserState.WaitingForTrackFilters, nextData);

        await botClient.SendMessage(chatId, ReplyMessages.TrackEnterFilters, cancellationToken: cancellationToken);
    }
}