using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.Domain;
using LinkTracker.Bot.DTOs;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class TrackCommand(IScrapperClient scrapperClient, ILogger<TrackCommand> logger, IUserStateManager stateManager) : IBotCommand
{
    private readonly string[] _supportedSchemes = [Uri.UriSchemeHttps, Uri.UriSchemeHttp];

    public string Command => "/track";
    public string Description => "Начать отслеживание ссылки";

    public UserState[] HandledStates => [UserState.WaitingForTrackUrl, UserState.WaitingForTrackTags, UserState.WaitingForTrackFilters];

    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var text = message.Text ?? string.Empty;
        var chatId = message.Chat.Id;

        var currentState = stateManager.GetState(chatId);

        if (text.StartsWith(Command))
        {
            await HandleInitialCommandAsync(botClient, chatId, text, cancellationToken);
            return;
        }

        switch (currentState)
        {
            case UserState.WaitingForTrackUrl:
                await HandleUrlInputAsync(botClient, chatId, text, cancellationToken);
                break;
            case UserState.WaitingForTrackTags:
                await HandleTagsInputAsync(botClient, chatId, text, cancellationToken);
                break;
            case UserState.WaitingForTrackFilters:
                await HandleFiltersInputAsync(botClient, chatId, text, cancellationToken);
                break;
        }
    }

    private async Task HandleInitialCommandAsync(ITelegramBotClient botClient, long chatId, string text, CancellationToken cancellationToken)
    {
        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length > 1)
        {
            var url = parts[1];
            logger.LogInformation("Пользователь {ChatId} инициировал /track сразу с URL: {Url}", chatId, url);
            await HandleUrlInputAsync(botClient, chatId, url, cancellationToken);
            return;
        }

        stateManager.SetState(chatId, UserState.WaitingForTrackUrl);
        await botClient.SendMessage(chatId, ReplyMessages.TrackEnterUrl, cancellationToken: cancellationToken);
    }

    private async Task HandleUrlInputAsync(ITelegramBotClient botClient, long chatId, string url, CancellationToken cancellationToken)
    {
        url = url.Trim();
        if (!IsUrlValid(url))
        {
            await botClient.SendMessage(chatId, ReplyMessages.TrackInvalidUrlFormat, cancellationToken: cancellationToken);
            stateManager.ClearState(chatId);
            return;
        }

        try
        {
            if (await IsLinkAlreadyTracked(chatId, url, cancellationToken))
            {
                await botClient.SendMessage(chatId, ReplyMessages.TrackLinkAlreadyTracked, cancellationToken: cancellationToken);
                stateManager.ClearState(chatId);
                return;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ошибка при проверке ссылок для {ChatId}. Скрапер недоступен.", chatId);
            await botClient.SendMessage(chatId, ReplyMessages.TrackServerError, cancellationToken: cancellationToken);
            stateManager.ClearState(chatId);
            return;
        }

        stateManager.SetState(chatId, UserState.WaitingForTrackTags, url);
        await botClient.SendMessage(chatId, ReplyMessages.TrackEnterTags, cancellationToken: cancellationToken);
    }

    private async Task HandleTagsInputAsync(ITelegramBotClient botClient, long chatId, string text, CancellationToken cancellationToken)
    {
        var state = stateManager.GetState<string>(chatId);
        var url = state.Data!;

        var tags = text == "/skip" ? [] : text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).ToList();

        var nextData = new TrackStateData(url, tags);
        stateManager.SetState(chatId, UserState.WaitingForTrackFilters, nextData);

        await botClient.SendMessage(chatId, ReplyMessages.TrackEnterFilters, cancellationToken: cancellationToken);
    }

    private async Task HandleFiltersInputAsync(ITelegramBotClient botClient, long chatId, string text, CancellationToken cancellationToken)
    {
        var state = stateManager.GetState<TrackStateData>(chatId);
        var data = state.Data!;

        var filters = text == "/skip" ? [] : text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).ToList();

        try
        {
            var request = new AddLinkRequest { Link = data.Url, Tags = data.Tags.ToArray(), Filters = filters.ToArray() };
            await scrapperClient.AddLinkAsync(chatId, request, cancellationToken);
            await botClient.SendMessage(chatId, ReplyMessages.TrackSuccess, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось сохранить ссылку {Url} для {ChatId}", data.Url, chatId);
            await botClient.SendMessage(chatId, ReplyMessages.TrackServerError, cancellationToken: cancellationToken);
        }

        stateManager.ClearState(chatId);
    }

    private async Task<bool> IsLinkAlreadyTracked(long chatId, string url, CancellationToken ct)
    {
        var linksResponse = await scrapperClient.GetLinksAsync(chatId,null, ct);
        return linksResponse.Links.Any(l => l.Url == url);
    }

    private bool IsUrlValid(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
               _supportedSchemes.Contains(uri.Scheme) &&
               !string.IsNullOrWhiteSpace(uri.Host) &&
               uri.Host.Contains('.');
    }

    internal record TrackStateData(string Url, List<string> Tags);
}