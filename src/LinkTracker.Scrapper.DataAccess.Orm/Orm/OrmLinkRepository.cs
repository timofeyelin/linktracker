using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.Exceptions;
using LinkTracker.Scrapper.DataAccess.Orm.Orm.Entities;
using Microsoft.EntityFrameworkCore;

namespace LinkTracker.Scrapper.DataAccess.Orm.Orm;

public class OrmLinkRepository(AppDbContext dbContext) : ILinkRepository
{
    public async Task<TrackedLink?> AddAsync(long tgChatId, string url, List<string> tags, List<string> filters, CancellationToken cancellationToken)
    {
        tags ??= [];
        filters ??= [];
        var source =
            url.Contains("github.com") ? "github"
            : url.Contains("stackoverflow.com") ? "stackoverflow"
            : "other";

        var link = await dbContext.Links.FirstOrDefaultAsync(l => l.Url == url, cancellationToken);
        if (link is null)
        {
            link = new LinkEntity { Url = url, Source = source };
            dbContext.Links.Add(link);
        }

        var alreadyTracked = await dbContext.Subscriptions.AnyAsync(s => s.ChatId == tgChatId && s.Link.Url == url, cancellationToken);

        if (alreadyTracked)
        {
            throw new LinkAlreadyTrackedException($"Вы уже отслеживаете ссылку {url}");
        }

        var subscription = new SubscriptionEntity
        {
            ChatId = tgChatId,
            Link = link,
            Filters = filters,
        };
        dbContext.Subscriptions.Add(subscription);

        if (tags.Count != 0)
        {
            var lowerTags = tags.Select(t => t.ToLower()).ToList();

            var existingTags = await dbContext.Tags.Where(t => t.ChatId == tgChatId && lowerTags.Contains(t.Name.ToLower())).ToListAsync(cancellationToken);

            foreach (var tagName in tags)
            {
                var tagEntity = existingTags.FirstOrDefault(t => t.Name.Equals(tagName, StringComparison.OrdinalIgnoreCase));

                if (tagEntity is null)
                {
                    tagEntity = new TagEntity { ChatId = tgChatId, Name = tagName };
                    dbContext.Tags.Add(tagEntity);
                }

                subscription.SubscriptionTags.Add(
                    new SubscriptionTagEntity
                    {
                        ChatId = tgChatId,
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
            TgChatId = tgChatId,
            Url = link.Url,
            Tags = tags,
            Filters = filters,
            LastUpdatedAt = link.LastObservedUpdateAt,
        };
    }

    public async Task<TrackedLink?> RemoveAsync(long tgChatId, string url, CancellationToken cancellationToken)
    {
        var subscription = await dbContext.Subscriptions.Include(s => s.Link).FirstOrDefaultAsync(s => s.ChatId == tgChatId && s.Link.Url == url, cancellationToken);

        if (subscription is null)
        {
            return null;
        }

        var trackedLink = new TrackedLink
        {
            Id = subscription.Link.Id,
            Url = subscription.Link.Url,
            LastUpdatedAt = subscription.Link.LastObservedUpdateAt,
        };

        dbContext.Subscriptions.Remove(subscription);
        await dbContext.SaveChangesAsync(cancellationToken);

        return trackedLink;
    }

    public async Task<List<TrackedLink>> GetAllByChatIdAsync(long tgChatId, int limit, int offset, CancellationToken cancellationToken)
    {
        return await dbContext
            .Subscriptions.Include(s => s.Link)
            .Where(s => s.ChatId == tgChatId)
            .OrderBy(s => s.Link.Id)
            .Skip(offset)
            .Take(limit)
            .Select(s => new TrackedLink
            {
                Id = s.Link.Id,
                TgChatId = s.ChatId,
                Url = s.Link.Url,
                Filters = s.Filters,
                LastUpdatedAt = s.Link.LastObservedUpdateAt,
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsAsync(long tgChatId, string url, CancellationToken cancellationToken)
    {
        return await dbContext.Subscriptions.AnyAsync(s => s.ChatId == tgChatId && s.Link.Url == url, cancellationToken);
    }

    public async Task<List<TrackedLink>> GetAllLinksAsync(int limit, int offset, CancellationToken cancellationToken)
    {
        return await dbContext
            .Links.OrderBy(l => l.Id)
            .Skip(offset)
            .Take(limit)
            .Select(l => new TrackedLink
            {
                Id = l.Id,
                Url = l.Url,
                LastUpdatedAt = l.LastObservedUpdateAt,
            })
            .ToListAsync(cancellationToken);
    }

    public async Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken)
    {
        await dbContext.Links.Where(l => l.Id == id).ExecuteUpdateAsync(s => s.SetProperty(l => l.LastObservedUpdateAt, newUpdatedAt).SetProperty(l => l.LastCheckedAt, DateTimeOffset.UtcNow), cancellationToken);
    }
}
