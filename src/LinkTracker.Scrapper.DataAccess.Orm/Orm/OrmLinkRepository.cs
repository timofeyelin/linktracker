using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.Exceptions;
using LinkTracker.Scrapper.DataAccess.Orm.Orm.Entities;
using Microsoft.EntityFrameworkCore;

namespace LinkTracker.Scrapper.DataAccess.Orm.Orm;

public class OrmLinkRepository(AppDbContext dbContext) : ILinkRepository
{
    public async Task<TrackedLink?> AddAsync(long chatId, string url, List<string> tags, List<string> filters, CancellationToken cancellationToken)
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

        var alreadyTracked = await dbContext.Subscriptions.AnyAsync(s => s.ChatId == chatId && s.Link.Url == url, cancellationToken);

        if (alreadyTracked)
        {
            throw new LinkAlreadyTrackedException($"Вы уже отслеживаете ссылку {url}");
        }

        var subscription = new SubscriptionEntity { ChatId = chatId, Link = link, Filters = filters };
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
                    tagEntity = new TagEntity { ChatId = chatId, Name = tagName };
                    dbContext.Tags.Add(tagEntity);
                }

                subscription.SubscriptionTags.Add(
                    new SubscriptionTagEntity { ChatId = chatId, Tag = tagEntity, Subscription = subscription }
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
            LastUpdatedAt = link.LastObservedUpdateAt
        };
    }

    public async Task<TrackedLink?> RemoveAsync(long chatId, string url, CancellationToken cancellationToken)
    {
        var subscription = await dbContext.Subscriptions.Include(s => s.Link).FirstOrDefaultAsync(s => s.ChatId == chatId && s.Link.Url == url, cancellationToken);

        if (subscription is null)
        {
            return null;
        }

        var trackedLink = new TrackedLink { Id = subscription.Link.Id, ChatId = chatId, Url = subscription.Link.Url, LastUpdatedAt = subscription.Link.LastObservedUpdateAt };

        dbContext.Subscriptions.Remove(subscription);
        await dbContext.SaveChangesAsync(cancellationToken);

        return trackedLink;
    }

    public async Task<List<TrackedLink>> GetAllByChatIdAsync(long chatId, string[]? tags, int limit, int offset, CancellationToken cancellationToken)
    {
        var query = dbContext.Subscriptions
            .Include(s => s.Link)
            .Where(s => s.ChatId == chatId);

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
                    LastUpdatedAt = s.Link.LastObservedUpdateAt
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
                LastUpdatedAt = s.Link.LastObservedUpdateAt
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsAsync(long chatId, string url, CancellationToken cancellationToken)
    {
        return await dbContext.Subscriptions.AnyAsync(s => s.ChatId == chatId && s.Link.Url == url, cancellationToken);
    }

    public async Task<List<TrackedLink>> GetAllLinksAsync(int limit, int offset, CancellationToken cancellationToken)
    {
        return await dbContext
            .Subscriptions
            .Include(s => s.Link)
            .OrderBy(s => s.Link.Id)
            .Skip(offset)
            .Take(limit)
            .Select(s => new TrackedLink { Id = s.Link.Id, ChatId = s.ChatId, Url = s.Link.Url, LastUpdatedAt = s.Link.LastObservedUpdateAt })
            .ToListAsync(cancellationToken);
    }

    public async Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken)
    {
        await dbContext.Links.Where(l => l.Id == id).ExecuteUpdateAsync(s => s.SetProperty(l => l.LastObservedUpdateAt, newUpdatedAt).SetProperty(l => l.LastCheckedAt, DateTimeOffset.UtcNow), cancellationToken);
    }
}