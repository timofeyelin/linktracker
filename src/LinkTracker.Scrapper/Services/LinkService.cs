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
        
        if (!IsSupportedAndValidUrl(url))
        {
            throw new NotSupportedLinkException(url);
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