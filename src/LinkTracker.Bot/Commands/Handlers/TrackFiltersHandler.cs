using System.Net;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.Domain;
using LinkTracker.Bot.DTO;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands.Handlers;

public class TrackFiltersHandler(IScrapperClient scrapperClient, ILogger<TrackFiltersHandler> logger, IUserStateManager stateManager) : IStateHandler
{
    public UserState HandledState => UserState.WaitingForTrackFilters;

    public async Task HandleAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var chatId = message.Chat.Id;
        var text = message.Text?.Trim() ?? string.Empty;

        var state = stateManager.GetState<TrackStateData>(chatId);
        if (state.Data == null)
        {
            logger.LogWarning("Состояние данных для {ChatId} пусто при попытке сохранить фильтры.", chatId);
            stateManager.ClearState(chatId);
            return;
        }

        var data = state.Data;
        var filters = text.Equals("/skip", StringComparison.OrdinalIgnoreCase) ? new List<string>() : text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).ToList();

        try
        {
            var request = new AddLinkRequest
            {
                Link = data.Url,
                Tags = data.Tags.ToArray(),
                Filters = filters.ToArray(),
            };

            await scrapperClient.AddLinkAsync(chatId, request, cancellationToken);

            await botClient.SendMessage(chatId, ReplyMessages.TrackSuccess, cancellationToken: cancellationToken);
            logger.LogInformation("Пользователь {ChatId} успешно начал отслеживать {Url}", chatId, data.Url);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            logger.LogWarning("Чат {ChatId} не найден при попытке добавить ссылку.", chatId);
            await botClient.SendMessage(chatId, "Ошибка: вы не зарегистрированы. Пожалуйста, введите /start.", cancellationToken: cancellationToken);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            logger.LogInformation("Ссылка {Url} уже отслеживается для {ChatId} (обнаружено на этапе сохранения).", data.Url, chatId);
            await botClient.SendMessage(chatId, ReplyMessages.TrackLinkAlreadyTracked, cancellationToken: cancellationToken);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
        {
            logger.LogWarning("Скрапер отклонил ссылку {Url} как неподдерживаемую.", data.Url);
            await botClient.SendMessage(chatId, ReplyMessages.TrackInvalidUrlFormat, cancellationToken: cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Ошибка связи со скрапером при сохранении ссылки для {ChatId}", chatId);
            await botClient.SendMessage(chatId, ReplyMessages.TrackServerError, cancellationToken: cancellationToken);
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("Операция добавления ссылки для {ChatId} отменена.", chatId);
            throw;
        }
        finally
        {
            stateManager.ClearState(chatId);
        }
    }
}
