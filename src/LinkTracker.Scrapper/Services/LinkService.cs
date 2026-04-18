using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Core.Exceptions;

namespace LinkTracker.Scrapper.Services;

public class LinkService(ILinkRepository linkRepository, ITgChatRepository chatRepository, ILogger<LinkService> logger) : ILinkService
{
    public async Task<TrackedLink?> AddLinkAsync(long chatId, string url, List<string> tags, List<string> filters, CancellationToken cancellationToken)
    {
        logger.LogDebug("Начато добавление ссылки {Url} для чата {ChatId}. Теги: {Tags}, Фильтры: {Filters}",
            url, chatId, tags, filters);

        if (!await chatRepository.ExistsAsync(chatId, cancellationToken))
        {
            logger.LogWarning("Попытка добавить ссылку для несуществующего чата {ChatId}", chatId);
            throw new ChatNotFoundException(chatId);
        }

        if (!IsSupportedAndValidUrl(url))
        {
            logger.LogWarning("Ссылка {Url} имеет неподдерживаемый формат", url);
            throw new NotSupportedLinkException(url);
        }

        var uri = new Uri(url);
        var host = uri.Host.ToLowerInvariant().Replace("www.", "");

        var source = host == "github.com" ? "github" : "stackoverflow";

        logger.LogDebug("Определен источник ссылки {Url}: {Source}", url, source);

        var link = await linkRepository.AddAsync(chatId, url, source, tags, filters, cancellationToken);

        if (link == null)
        {
            logger.LogWarning("Ссылка {Url} уже отслеживается в чате {ChatId}", url, chatId);
            throw new LinkAlreadyTrackedException(url);
        }

        logger.LogDebug("Ссылка {Url} успешно поставлена на отслеживание для чата {ChatId}. ID ссылки: {LinkId}",
            url, chatId, link.Id);

        return link;
    }

    public async Task<TrackedLink?> RemoveLinkAsync(long chatId, string url, CancellationToken cancellationToken)
    {
        logger.LogDebug("Запрос на удаление ссылки {Url} из чата {ChatId}", url, chatId);

        if (!await chatRepository.ExistsAsync(chatId, cancellationToken))
        {
            logger.LogWarning("Попытка удалить ссылку из несуществующего чата {ChatId}", chatId);
            throw new ChatNotFoundException(chatId);
        }

        var removedLink = await linkRepository.RemoveAsync(chatId, url, cancellationToken);

        if (removedLink == null)
        {
            logger.LogWarning("Ссылка {Url} не найдена в списке отслеживания чата {ChatId}", url, chatId);
            throw new LinkNotFoundException(url);
        }

        logger.LogDebug("Ссылка {Url} успешно удалена для чата {ChatId}. ID удаленной ссылки: {LinkId}",
            url, chatId, removedLink.Id);

        return removedLink;
    }

    public async Task<List<TrackedLink>> GetLinksAsync(long chatId, string[]? tags, int limit, int offset, CancellationToken cancellationToken)
    {
        logger.LogDebug("Запрос списка ссылок для чата {ChatId}. Фильтр по тегам: {Tags}, Limit: {Limit}, Offset: {Offset}",
            chatId, tags ?? Array.Empty<string>(), limit, offset);

        if (!await chatRepository.ExistsAsync(chatId, cancellationToken))
        {
            logger.LogWarning("Запрос списка ссылок для несуществующего чата {ChatId}", chatId);
            throw new ChatNotFoundException(chatId);
        }

        var links = await linkRepository.GetAllByChatIdAsync(chatId, tags, limit, offset, cancellationToken);

        logger.LogDebug("Для чата {ChatId} получено {Count} ссылок", chatId, links.Count);
        return links;
    }

    public async Task<List<TrackedLink>> GetAllLinksAsync(int limit, int offset, CancellationToken cancellationToken)
    {
        logger.LogDebug("Запрос всех ссылок системы. Limit: {Limit}, Offset: {Offset}", limit, offset);

        var links = await linkRepository.GetAllLinksAsync(limit, offset, cancellationToken);

        logger.LogDebug("Всего получено {Count} ссылок из базы данных", links.Count);
        return links;
    }

    public async Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken)
    {
        logger.LogDebug("Обновление времени проверки для ссылки {LinkId}. Новое значение: {NewUpdatedAt}",
            id, newUpdatedAt);

        await linkRepository.UpdateLinkLastUpdatedAsync(id, newUpdatedAt, cancellationToken);

        logger.LogDebug("Время проверки для ссылки {LinkId} успешно обновлено", id);
    }

    public async Task UpdateLinkCheckedAtAsync(long id, DateTimeOffset checkedAt, CancellationToken cancellationToken)
    {
        logger.LogDebug("Обновление last_checked_at для ссылки {LinkId}. Значение: {CheckedAt}",
            id, checkedAt);

        await linkRepository.UpdateLinkCheckedAtAsync(id, checkedAt, cancellationToken);

        logger.LogDebug("Last_checked_at для ссылки {LinkId} успешно обновлено", id);
    }

    public async Task UpdateLinksCheckedAtAsync(IReadOnlyCollection<long> ids, DateTimeOffset checkedAt, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return;
        }

        var uniqueIds = ids.Distinct().ToArray();
        logger.LogDebug("Пакетное обновление last_checked_at для {Count} ссылок. Значение: {CheckedAt}", uniqueIds.Length, checkedAt);

        await linkRepository.UpdateLinksCheckedAtAsync(uniqueIds, checkedAt, cancellationToken);

        logger.LogDebug("Пакетное обновление last_checked_at завершено для {Count} ссылок", uniqueIds.Length);
    }

    public async Task<List<LinkForUpdate>> GetLinksForUpdateAsync(int batchSize, TimeSpan expirationTime, CancellationToken cancellationToken)
    {
        logger.LogDebug("Запрос ссылок для обновления. BatchSize: {BatchSize}, ExpirationTime: {ExpirationTime}",
            batchSize, expirationTime);

        var links = await linkRepository.GetLinksForUpdateAsync(batchSize, expirationTime, cancellationToken);

        logger.LogDebug("Получено {Count} ссылок, требующих проверки", links.Count);
        return links;
    }

    public async Task<bool> CheckLinkExistsAsync(long chatId, string url, CancellationToken cancellationToken)
    {
        logger.LogDebug("Проверка наличия ссылки {Url} в чате {ChatId}", url, chatId);

        var exists = await linkRepository.ExistsAsync(chatId, url, cancellationToken);

        logger.LogDebug("Результат проверки ссылки {Url} для чата {ChatId}: {Exists}", url, chatId, exists);
        return exists;
    }

    private static bool IsSupportedAndValidUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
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