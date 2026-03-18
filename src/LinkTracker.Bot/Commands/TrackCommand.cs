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
            var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 1)
            {
                var url = parts[1];
                logger.LogInformation("Пользователь {ChatId} инициировал /track сразу с URL: {Url}", chatId, url);
                if (!IsUrlValid(url))
                {
                    await botClient.SendMessage(chatId, ReplyMessages.TrackInvalidUrlFormat, cancellationToken: cancellationToken);
                    stateManager.ClearState(chatId);
                    return;
                }

                if (await IsLinkAlreadyTracked(chatId, url, cancellationToken))
                {
                    await botClient.SendMessage(chatId, ReplyMessages.TrackLinkAlreadyTracked, cancellationToken: cancellationToken);
                    return;
                }

                stateManager.SetState(chatId, UserState.WaitingForTrackTags, url);
                await botClient.SendMessage(chatId, ReplyMessages.TrackEnterTags, cancellationToken: cancellationToken);
                return;
            }

            stateManager.SetState(chatId, UserState.WaitingForTrackUrl);
            await botClient.SendMessage(chatId, ReplyMessages.TrackEnterUrl, cancellationToken: cancellationToken);
            return;
        }

        if (currentState.State == UserState.WaitingForTrackUrl)
        {
            var url = text.Trim();
            if (!IsUrlValid(url))
            {
                await botClient.SendMessage(chatId, ReplyMessages.TrackInvalidUrlFormat, cancellationToken: cancellationToken);
                stateManager.ClearState(chatId);
                return;
            }

            if (await IsLinkAlreadyTracked(chatId, url, cancellationToken))
            {
                await botClient.SendMessage(chatId, ReplyMessages.TrackLinkAlreadyTracked, cancellationToken: cancellationToken);
                stateManager.ClearState(chatId);
                return;
            }

            stateManager.SetState(chatId, UserState.WaitingForTrackTags, url);
            await botClient.SendMessage(chatId, ReplyMessages.TrackEnterTags, cancellationToken: cancellationToken);
            return;
        }

        if (currentState.State == UserState.WaitingForTrackTags)
        {
            var url = currentState.Data!;
            var tags = text == "/skip" ? new List<string>() : text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).ToList();

            var tagsJoined = string.Join(",", tags);
            stateManager.SetState(chatId, UserState.WaitingForTrackFilters, $"{url}\n{tagsJoined}");
            await botClient.SendMessage(chatId, ReplyMessages.TrackEnterFilters, cancellationToken: cancellationToken);
            return;
        }

        if (currentState.State == UserState.WaitingForTrackFilters)
        {
            var dataParts = currentState.Data!.Split('\n');
            var url = dataParts[0];
            var tags = dataParts.Length > 1 && !string.IsNullOrEmpty(dataParts[1]) ? dataParts[1].Split(',').ToList() : new List<string>();
            var filters = text == "/skip" ? [] : text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).ToList();

            try
            {
                var request = new AddLinkRequest { Link = url, Tags = tags.ToArray(), Filters = filters.ToArray() };

                await scrapperClient.AddLinkAsync(chatId, request, cancellationToken);

                await botClient.SendMessage(chatId, ReplyMessages.TrackSuccess, cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Не удалось сохранить ссылку {Url} для {ChatId}", url, chatId);
                await botClient.SendMessage(chatId, ReplyMessages.TrackServerError, cancellationToken: cancellationToken);
            }

            stateManager.ClearState(chatId);
        }
    }

    private async Task<bool> IsLinkAlreadyTracked(long chatId, string url, CancellationToken ct)
    {
        try
        {
            var linksResponse = await scrapperClient.GetLinksAsync(chatId, ct);
            return linksResponse.Links.Any(l => l.Url == url);
        }
        catch
        {
            return false;
        }
    }

    private bool IsUrlValid(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
               _supportedSchemes.Contains(uri.Scheme) &&
               !string.IsNullOrWhiteSpace(uri.Host) &&
               uri.Host.Contains('.');
    }
}