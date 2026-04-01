using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.Exceptions;

namespace LinkTracker.Scrapper.Services;

public class LinkService(ILinkRepository linkRepository, ITgChatRepository chatRepository) : ILinkService
{
    public async Task<TrackedLink?> AddLinkAsync(long chatId, string url, List<string> tags, List<string> filters, CancellationToken cancellationToken)
    {
        if (!await chatRepository.ExistsAsync(chatId, cancellationToken))
        {
            throw new ChatNotFoundException(chatId);
        }

        if (!IsSupportedAndValidUrl(url))
        {
            throw new NotSupportedLinkException(url);
        }

        var link = await linkRepository.AddAsync(chatId, url, tags, filters, cancellationToken);
        return link ?? throw new LinkAlreadyTrackedException(url);
    }

    public async Task<TrackedLink?> RemoveLinkAsync(long chatId, string url, CancellationToken cancellationToken)
    {
        if (!await chatRepository.ExistsAsync(chatId, cancellationToken))
        {
            throw new ChatNotFoundException(chatId);
        }

        var removedLink = await linkRepository.RemoveAsync(chatId, url, cancellationToken);

        if (removedLink == null)
        {
            throw new LinkNotFoundException(url);
        }

        return removedLink;
    }

    public async Task<List<TrackedLink>> GetLinksAsync(long chatId, string[]? tags, int limit, int offset, CancellationToken cancellationToken)
    {
        if (!await chatRepository.ExistsAsync(chatId, cancellationToken))
        {
            throw new ChatNotFoundException(chatId);
        }

        return await linkRepository.GetAllByChatIdAsync(chatId, tags, limit, offset, cancellationToken);
    }

    public async Task<List<TrackedLink>> GetAllLinksAsync(int limit, int offset, CancellationToken cancellationToken)
    {
        return await linkRepository.GetAllLinksAsync(limit, offset, cancellationToken);
    }

    public async Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken)
    {
        await linkRepository.UpdateLinkLastUpdatedAsync(id, newUpdatedAt, cancellationToken);
    }

    public async Task<bool> CheckLinkExistsAsync(long chatId, string url, CancellationToken cancellationToken)
    {
        return await linkRepository.ExistsAsync(chatId, url, cancellationToken);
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