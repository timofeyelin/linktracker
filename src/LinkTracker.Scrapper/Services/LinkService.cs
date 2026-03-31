using LinkTracker.Scrapper.Abstractions;
using LinkTracker.Scrapper.Domain;
using LinkTracker.Scrapper.Exceptions;

namespace LinkTracker.Scrapper.Services;

public class LinkService(ILinkRepository linkRepository, ITgChatRepository chatRepository) : ILinkService
{
    public async Task<TrackedLink?> AddLinkAsync(long tgChatId, string url, List<string> tags, List<string> filters, CancellationToken cancellationToken)
    {
        if (!await chatRepository.ExistsAsync(tgChatId, cancellationToken))
        {
            throw new ChatNotFoundException(tgChatId);
        }

        var link = await linkRepository.AddAsync(tgChatId, url, tags, filters, cancellationToken);
        return link ?? throw new LinkAlreadyTrackedException(url);
    }

    public async Task<TrackedLink?> RemoveLinkAsync(long tgChatId, string url, CancellationToken cancellationToken)
    {
        if (!await chatRepository.ExistsAsync(tgChatId, cancellationToken))
        {
            throw new ChatNotFoundException(tgChatId);
        }

        var removedLink = await linkRepository.RemoveAsync(tgChatId, url, cancellationToken);

        if (removedLink == null)
        {
            throw new LinkNotFoundException(url);
        }

        return removedLink;
    }

    public async Task<List<TrackedLink>> GetLinksAsync(long tgChatId, string[]? tags, CancellationToken cancellationToken)
    {
        if (!await chatRepository.ExistsAsync(tgChatId, cancellationToken))
        {
            throw new ChatNotFoundException(tgChatId);
        }

        return await linkRepository.GetAllByChatIdAsync(tgChatId, tags, cancellationToken);
    }

    public async Task<List<TrackedLink>> GetAllLinksAsync(CancellationToken cancellationToken)
    {
        return await linkRepository.GetAllLinksAsync(cancellationToken);
    }

    public async Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken)
    {
        await linkRepository.UpdateLinkLastUpdatedAsync(id, newUpdatedAt, cancellationToken);
    }

    public async Task<bool> CheckLinkExistsAsync(long tgChatId, string url, CancellationToken cancellationToken)
    {
        return await linkRepository.ExistsAsync(tgChatId, url, cancellationToken);
    }
}