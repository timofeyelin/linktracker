using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Exceptions;

namespace LinkTracker.Scrapper.Services;

public class TgChatService(ITgChatRepository chatRepository) : ITgChatService
{
    public async Task<bool> RegisterChatAsync(long tgChatId, CancellationToken cancellationToken)
    {
        var success = await chatRepository.AddAsync(tgChatId, cancellationToken);
        if (!success)
        {
            throw new ChatAlreadyExistsException(tgChatId);
        }

        return true;
    }

    public async Task<bool> DeleteChatAsync(long tgChatId, CancellationToken cancellationToken)
    {
        var success = await chatRepository.RemoveAsync(tgChatId, cancellationToken);
        if (!success)
        {
            throw new ChatNotFoundException(tgChatId);
        }

        return true;
    }

    public Task<bool> CheckChatExistsAsync(long tgChatId, CancellationToken cancellationToken)
    {
        return chatRepository.ExistsAsync(tgChatId, cancellationToken);
    }
}