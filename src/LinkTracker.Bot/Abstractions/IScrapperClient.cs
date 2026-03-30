using LinkTracker.Bot.DTOs;

namespace LinkTracker.Bot.Abstractions;

public interface IScrapperClient
{
    Task RegisterChatAsync(long id, CancellationToken cancellationToken = default);
    Task DeleteChatAsync(long id, CancellationToken cancellationToken = default);
    Task<ListLinksResponse> GetLinksAsync(long tgChatId, string[]? tags = null, CancellationToken cancellationToken = default);
    Task<LinkResponse> AddLinkAsync(long tgChatId, AddLinkRequest request, CancellationToken cancellationToken = default);
    Task<LinkResponse> RemoveLinkAsync(long tgChatId, RemoveLinkRequest request, CancellationToken cancellationToken = default);
    Task<bool> CheckLinkExistsAsync(long tgChatId, string url, CancellationToken cancellationToken = default);
}