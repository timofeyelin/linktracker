using LinkTracker.Bot.DTO;

namespace LinkTracker.Bot.Abstractions;

public interface IScrapperClient
{
    Task RegisterChatAsync(long chatId, CancellationToken cancellationToken = default);
    Task DeleteChatAsync(long chatId, CancellationToken cancellationToken = default);
    Task<ListLinksResponse> GetLinksAsync(long chatId, string[]? tags = null, CancellationToken cancellationToken = default);
    Task<LinkResponse> AddLinkAsync(long chatId, AddLinkRequest request, CancellationToken cancellationToken = default);
    Task<LinkResponse> RemoveLinkAsync(long chatId, RemoveLinkRequest request, CancellationToken cancellationToken = default);
    Task<bool> CheckLinkExistsAsync(long chatId, string url, CancellationToken cancellationToken = default);
}
