using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands.Handlers;

public class TrackUrlHandler(
    IScrapperClient scrapperClient,
    IUserStateManager stateManager,
    ILogger<TrackUrlHandler> logger) : IStateHandler
{
    private readonly string[] _supportedSchemes = [Uri.UriSchemeHttps, Uri.UriSchemeHttp];

    public UserState HandledState => UserState.WaitingForTrackUrl;

    public async Task HandleAsync(ITelegramBotClient botClient, Message message, CancellationToken ct)
    {
        var chatId = message.Chat.Id;
        var url = message.Text?.Trim() ?? string.Empty;

        if (!IsUrlValid(url))
        {
            logger.LogInformation("Пользователь {ChatId} ввел невалидный URL: {Url}", chatId, url);
            await botClient.SendMessage(chatId, ReplyMessages.TrackInvalidUrlFormat, cancellationToken: ct);
            return;
        }

        try
        {
            if (await IsLinkAlreadyTracked(chatId, url, ct))
            {
                logger.LogInformation("Пользователь {ChatId} попытался добавить уже отслеживаемую ссылку: {Url}", chatId, url);

                stateManager.ClearState(chatId);
                await botClient.SendMessage(chatId, ReplyMessages.TrackLinkAlreadyTracked, cancellationToken: ct);
                return;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ошибка при проверке ссылок для {ChatId}. Скрапер недоступен.", chatId);

            stateManager.ClearState(chatId);
            await botClient.SendMessage(chatId, ReplyMessages.TrackServerError, cancellationToken: ct);
            return;
        }

        logger.LogInformation("Пользователь {ChatId} прошел валидацию URL. Ожидаем теги.", chatId);
        stateManager.SetState(chatId, UserState.WaitingForTrackTags, url);
        await botClient.SendMessage(chatId, ReplyMessages.TrackEnterTags, cancellationToken: ct);
    }

    private async Task<bool> IsLinkAlreadyTracked(long chatId, string url, CancellationToken ct)
    {
        return await scrapperClient.CheckLinkExistsAsync(chatId, url, ct);
    }

    private bool IsUrlValid(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            !_supportedSchemes.Contains(uri.Scheme) ||
            string.IsNullOrWhiteSpace(uri.Host))
        {
            return false;
        }
        
        var host = uri.Host.ToLowerInvariant().Replace("www.", "");
        
        var segments = uri.AbsolutePath.Trim('/').Split('/');

        return host switch
        {
            "github.com" => segments.Length >= 2,
            
            "stackoverflow.com" => segments.Length >= 2 &&
                                   segments[0].Equals("questions", StringComparison.OrdinalIgnoreCase) &&
                                   long.TryParse(segments[1], out _),

            _ => false
        };
    }
}