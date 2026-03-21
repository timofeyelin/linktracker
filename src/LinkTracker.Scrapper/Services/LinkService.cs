using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.Exceptions;

namespace LinkTracker.Scrapper.Services;

public class LinkService : ILinkService
{
    private readonly ITgChatRepository _chatRepository;
    private readonly ILinkRepository _linkRepository;

    public LinkService(ILinkRepository linkRepository, ITgChatRepository chatRepository)
    {
        _linkRepository = linkRepository;
        _chatRepository = chatRepository;
    }

    public async Task<TrackedLink?> AddLinkAsync(long tgChatId, string url, List<string> tags, List<string> filters, CancellationToken cancellationToken)
    {
        if (!await _chatRepository.ExistsAsync(tgChatId, cancellationToken))
        {
            throw new ChatNotFoundException(tgChatId);
        }

        var link = await _linkRepository.AddAsync(tgChatId, url, tags, filters, cancellationToken);
        return link ?? throw new LinkAlreadyTrackedException(url);
    }

    public async Task<TrackedLink?> RemoveLinkAsync(long tgChatId, string url, CancellationToken cancellationToken)
    {
        if (!await _chatRepository.ExistsAsync(tgChatId, cancellationToken))
        {
            throw new ChatNotFoundException(tgChatId);
        }

        var removedLink = await _linkRepository.RemoveAsync(tgChatId, url, cancellationToken);

        if (removedLink == null)
        {
            throw new LinkNotFoundException(url);
        }

        return removedLink;
    }

    public async Task<List<TrackedLink>> GetLinksAsync(long tgChatId, int limit, int offset, CancellationToken cancellationToken)
    {
        if (!await _chatRepository.ExistsAsync(tgChatId, cancellationToken))
        {
            throw new ChatNotFoundException(tgChatId);
        }

        return await _linkRepository.GetAllByChatIdAsync(tgChatId, limit, offset, cancellationToken);
    }

    public async Task<List<TrackedLink>> GetAllLinksAsync(int limit, int offset, CancellationToken cancellationToken)
    {
        return await _linkRepository.GetAllLinksAsync(limit, offset, cancellationToken);
    }

    public async Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken)
    {
        await _linkRepository.UpdateLinkLastUpdatedAsync(id, newUpdatedAt, cancellationToken);
    }
}