using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Exceptions;

namespace LinkTracker.Scrapper.Services;

public class TgChatService(ITgChatRepository chatRepository) : ITgChatService
{
    public async Task<bool> RegisterChatAsync(long chatId, CancellationToken cancellationToken)
    {
        var success = await chatRepository.AddAsync(chatId, cancellationToken);
        if (!success)
        {
            throw new ChatAlreadyExistsException(chatId);
        }

        return true;
    }

    public async Task<bool> DeleteChatAsync(long chatId, CancellationToken cancellationToken)
    {
        var success = await chatRepository.RemoveAsync(chatId, cancellationToken);
        if (!success)
        {
            throw new ChatNotFoundException(chatId);
        }

        return true;
    }

    public Task<bool> CheckChatExistsAsync(long chatId, CancellationToken cancellationToken)
    {
        return chatRepository.ExistsAsync(chatId, cancellationToken);
    }
}