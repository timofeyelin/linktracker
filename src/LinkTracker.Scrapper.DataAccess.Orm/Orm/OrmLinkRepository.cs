using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Core.Exceptions;
using LinkTracker.Scrapper.DataAccess.Orm.Orm.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace LinkTracker.Scrapper.DataAccess.Orm.Orm;

public class OrmLinkRepository(AppDbContext dbContext, ILogger<OrmLinkRepository> _logger) : ILinkRepository
{
    private static readonly TimeSpan LinkReservationTtl = TimeSpan.FromMinutes(5);

    public async Task<TrackedLink?> AddAsync(long chatId, string url, string source, List<string> tags, List<string> filters, CancellationToken cancellationToken)
    {
        tags ??= [];
        filters ??= [];

        for (var i = 0; i < 2; i++)
        {
            try
            {
                var link = await dbContext.Links.FirstOrDefaultAsync(l => l.Url == url, cancellationToken);

                if (link is null)
                {
                    _logger.LogDebug("В системе создается новая уникальная запись ресурса: {Url}", url);
                    link = new LinkEntity { Url = url, Source = source };
                    dbContext.Links.Add(link);
                }

                var alreadyTracked = await dbContext.Subscriptions.AnyAsync(s => s.ChatId == chatId && s.LinkId == link.Id, cancellationToken);

                if (alreadyTracked)
                {
                    _logger.LogWarning("Конфликт: подписка чата {ChatId} на {Url} уже существует в БД", chatId, url);
                    throw new LinkAlreadyTrackedException($"Вы уже отслеживаете ссылку {url}");
                }

                var subscription = new SubscriptionEntity
                {
                    ChatId = chatId,
                    Link = link,
                    Filters = filters,
                };
                dbContext.Subscriptions.Add(subscription);

                if (tags.Count != 0)
                {
                    var lowerTags = tags.Select(t => t.ToLower()).ToList();
                    var existingTags = await dbContext.Tags.Where(t => t.ChatId == chatId && lowerTags.Contains(t.Name.ToLower())).ToListAsync(cancellationToken);

                    foreach (var tagName in tags)
                    {
                        var tagEntity = existingTags.FirstOrDefault(t => t.Name.Equals(tagName, StringComparison.OrdinalIgnoreCase));

                        if (tagEntity is null)
                        {
                            _logger.LogDebug("Для чата {ChatId} создается новый тег в БД: {TagName}", chatId, tagName);
                            tagEntity = new TagEntity { ChatId = chatId, Name = tagName };
                            dbContext.Tags.Add(tagEntity);
                        }

                        subscription.SubscriptionTags.Add(
                            new SubscriptionTagEntity
                            {
                                ChatId = chatId,
                                Tag = tagEntity,
                                Subscription = subscription,
                            }
                        );
                    }
                }

                await dbContext.SaveChangesAsync(cancellationToken);

                return new TrackedLink
                {
                    Id = link.Id,
                    ChatId = chatId,
                    Url = link.Url,
                    Tags = tags,
                    Filters = filters,
                    LastUpdatedAt = link.LastObservedUpdateAt,
                };
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" } pgEx)
            {
                dbContext.ChangeTracker.Clear();

                if (pgEx.ConstraintName == "subscriptions_chat_id_link_id_key" && i == 0)
                {
                    throw new LinkAlreadyTrackedException($"Вы уже отслеживаете ссылку {url}");
                }

                if (i == 1)
                {
                    throw;
                }

                _logger.LogWarning("Обнаружено состояние гонки данных при добавлении ссылки. Повторная попытка: {Url}", url);
            }
        }

        return null;
    }

    public async Task<TrackedLink?> RemoveAsync(long chatId, string url, CancellationToken cancellationToken)
    {
        var subscription = await dbContext.Subscriptions.Include(s => s.Link).Include(s => s.SubscriptionTags).ThenInclude(st => st.Tag).FirstOrDefaultAsync(s => s.ChatId == chatId && s.Link.Url == url, cancellationToken);

        if (subscription is null)
        {
            _logger.LogDebug("Запись подписки чата {ChatId} на {Url} не найдена для удаления", chatId, url);
            return null;
        }

        var trackedLink = new TrackedLink
        {
            Id = subscription.Link.Id,
            ChatId = chatId,
            Url = subscription.Link.Url,
            Filters = subscription.Filters,
            Tags = subscription.SubscriptionTags.Select(st => st.Tag.Name).ToList(),
            LastUpdatedAt = subscription.Link.LastObservedUpdateAt,
        };

        dbContext.Subscriptions.Remove(subscription);
        await dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogDebug("Подписка {ChatId} на {Url} физически удалена из базы данных", chatId, url);
        return trackedLink;
    }

    public async Task<List<TrackedLink>> GetAllByChatIdAsync(long chatId, string[]? tags, int limit, int offset, CancellationToken cancellationToken)
    {
        _logger.LogDebug("Формирование SQL-запроса подписок для чата {ChatId}. Смещение: {Offset}, Лимит: {Limit}", chatId, offset, limit);

        var query = dbContext.Subscriptions.Include(s => s.Link).Where(s => s.ChatId == chatId);

        if (tags is not { Length: > 0 })
        {
            return await query
                .OrderBy(s => s.Link.Id)
                .Skip(offset)
                .Take(limit)
                .Select(s => new TrackedLink
                {
                    Id = s.Link.Id,
                    ChatId = s.ChatId,
                    Url = s.Link.Url,
                    Filters = s.Filters,
                    Tags = s.SubscriptionTags.Select(st => st.Tag.Name).ToList(),
                    LastUpdatedAt = s.Link.LastObservedUpdateAt,
                })
                .ToListAsync(cancellationToken);
        }

        {
            var lowerTags = tags.Select(t => t.ToLower()).ToList();
            query = query.Where(s => s.SubscriptionTags.Any(st => lowerTags.Contains(st.Tag.Name.ToLower())));
        }

        return await query
            .OrderBy(s => s.Link.Id)
            .Skip(offset)
            .Take(limit)
            .Select(s => new TrackedLink
            {
                Id = s.Link.Id,
                ChatId = s.ChatId,
                Url = s.Link.Url,
                Filters = s.Filters,
                Tags = s.SubscriptionTags.Select(st => st.Tag.Name).ToList(),
                LastUpdatedAt = s.Link.LastObservedUpdateAt,
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsAsync(long chatId, string url, CancellationToken cancellationToken)
    {
        return await dbContext.Subscriptions.AnyAsync(s => s.ChatId == chatId && s.Link.Url == url, cancellationToken);
    }

    public async Task<List<TrackedLink>> GetAllLinksAsync(int limit, int offset, CancellationToken cancellationToken)
    {
        _logger.LogDebug("Массовое чтение подписок из БД. Offset: {Offset}, Limit: {Limit}", offset, limit);
        return await dbContext
            .Subscriptions.OrderBy(s => s.Link.Id)
            .ThenBy(s => s.Id)
            .Skip(offset)
            .Take(limit)
            .Select(s => new TrackedLink
            {
                Id = s.Link.Id,
                ChatId = s.ChatId,
                Url = s.Link.Url,
                Filters = s.Filters,
                Tags = s.SubscriptionTags.Select(st => st.Tag.Name).ToList(),
                LastUpdatedAt = s.Link.LastObservedUpdateAt,
                LastCheckedAt = s.Link.LastCheckedAt,
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<List<LinkForUpdate>> GetLinksForUpdateAsync(int batchSize, TimeSpan expirationTime, CancellationToken cancellationToken)
    {
        var candidateLinks = await dbContext
            .Links.FromSqlInterpolated(
                $"""

                            WITH candidates AS (
                                SELECT id
                                FROM links
                                WHERE (last_checked_at IS NULL OR last_checked_at <= now() - {expirationTime})
                                  AND (check_reserved_until IS NULL OR check_reserved_until <= now())
                                  AND EXISTS (SELECT 1 FROM subscriptions s WHERE s.link_id = links.id)
                                ORDER BY last_checked_at ASC NULLS FIRST, id ASC
                                LIMIT {batchSize}
                                FOR UPDATE SKIP LOCKED
                            )
                            UPDATE links AS l
                            SET check_reserved_until = now() + {LinkReservationTtl}
                            FROM candidates c
                            WHERE l.id = c.id
                            RETURNING l.*
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        if (candidateLinks.Count == 0)
        {
            return [];
        }

        var candidateIds = candidateLinks.Select(l => l.Id).ToList();

        return await dbContext
            .Links.Where(l => candidateIds.Contains(l.Id))
            .Select(l => new LinkForUpdate
            {
                Id = l.Id,
                Url = l.Url,
                LastUpdatedAt = l.LastObservedUpdateAt,
                LastCheckedAt = l.LastCheckedAt,
                Subscriptions = l
                    .Subscriptions.Select(s => new SubscriptionJsonDto
                    {
                        ChatId = s.ChatId,
                        Filters = s.Filters,
                        Tags = s.SubscriptionTags.Select(st => st.Tag.Name).ToList(),
                    })
                    .ToList(),
            })
            .ToListAsync(cancellationToken);
    }

    public async Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken)
    {
        var rowsAffected = await dbContext.Links.Where(l => l.Id == id).ExecuteUpdateAsync(s => s.SetProperty(l => l.LastObservedUpdateAt, newUpdatedAt).SetProperty(l => l.LastCheckedAt, DateTimeOffset.UtcNow).SetProperty(l => l.CheckReservedUntil, (DateTimeOffset?)null), cancellationToken);

        if (rowsAffected == 0)
        {
            _logger.LogWarning("Команда обновления выполнена, но запись ссылки с ID {LinkId} не найдена в БД", id);
        }
        else
        {
            _logger.LogDebug("Успешное прямое обновление метаданных ссылки ID {LinkId} в базе данных", id);
        }
    }

    public async Task UpdateLinkCheckedAtAsync(long id, DateTimeOffset checkedAt, CancellationToken cancellationToken)
    {
        var rowsAffected = await dbContext.Links.Where(l => l.Id == id).ExecuteUpdateAsync(s => s.SetProperty(l => l.LastCheckedAt, checkedAt).SetProperty(l => l.CheckReservedUntil, (DateTimeOffset?)null), cancellationToken);

        if (rowsAffected == 0)
        {
            _logger.LogWarning("Команда обновления выполнена, но запись ссылки с ID {LinkId} не найдена в БД", id);
        }
        else
        {
            _logger.LogDebug("Успешное обновление last_checked_at для ссылки ID {LinkId} в базе данных", id);
        }
    }

    public async Task UpdateLinksCheckedAtAsync(IReadOnlyCollection<long> ids, DateTimeOffset checkedAt, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return;
        }

        var rowsAffected = await dbContext.Links.Where(l => ids.Contains(l.Id)).ExecuteUpdateAsync(s => s.SetProperty(l => l.LastCheckedAt, checkedAt).SetProperty(l => l.CheckReservedUntil, (DateTimeOffset?)null), cancellationToken);

        if (rowsAffected == 0)
        {
            _logger.LogWarning("Пакетное обновление last_checked_at не затронуло ни одной строки");
        }
        else
        {
            _logger.LogDebug("Пакетное обновление last_checked_at выполнено для {RowsAffected} ссылок", rowsAffected);
        }
    }
}
