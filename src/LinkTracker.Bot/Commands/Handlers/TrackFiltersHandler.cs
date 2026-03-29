using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.Domain;
using LinkTracker.Bot.DTOs;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands.Handlers;

public class TrackFiltersHandler(
    IScrapperClient scrapperClient,
    ILogger<TrackFiltersHandler> logger,
    IUserStateManager stateManager) : IStateHandler
{
    public UserState HandledState => UserState.WaitingForTrackFilters;

    public async Task HandleAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var chatId = message.Chat.Id;
        var text = message.Text?.Trim() ?? string.Empty;

        var state = stateManager.GetState<TrackStateData>(chatId);
        var data = state.Data!;

        var filters = text == "/skip"
            ? new List<string>()
            : text.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(t => t.Trim())
                .ToList();

        try
        {
            var request = new AddLinkRequest { Link = data.Url, Tags = data.Tags.ToArray(), Filters = filters.ToArray() };

            await scrapperClient.AddLinkAsync(chatId, request, cancellationToken);

            await botClient.SendMessage(chatId, ReplyMessages.TrackSuccess, cancellationToken: cancellationToken);
            logger.LogInformation("Пользователь {ChatId} успешно начал отслеживать {Url}", chatId, data.Url);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось сохранить ссылку {Url} для {ChatId}. Скрапер недоступен или вернул ошибку.", data.Url, chatId);
            await botClient.SendMessage(chatId, ReplyMessages.TrackServerError, cancellationToken: cancellationToken);
        }
        finally
        {
            stateManager.ClearState(chatId);
        }
    }
}