using LinkTracker.Scrapper.Abstractions;
using LinkTracker.Scrapper.Exceptions;

namespace LinkTracker.Scrapper.Services;

public class TgChatService : ITgChatService
{
    private readonly ITgChatRepository _chatRepository;

    public TgChatService(ITgChatRepository chatRepository)
    {
        _chatRepository = chatRepository;
    }

    public async Task<bool> RegisterChatAsync(long tgChatId, CancellationToken cancellationToken)
    {
        var success = await _chatRepository.AddAsync(tgChatId, cancellationToken);
        if (!success)
        {
            throw new ChatAlreadyExistsException(tgChatId);
        }

        return true;
    }

    public async Task<bool> DeleteChatAsync(long tgChatId, CancellationToken cancellationToken)
    {
        var success = await _chatRepository.RemoveAsync(tgChatId, cancellationToken);
        if (!success)
        {
            throw new ChatNotFoundException(tgChatId);
        }

        return true;
    }

    public Task<bool> CheckChatExistsAsync(long tgChatId, CancellationToken cancellationToken)
    {
        return _chatRepository.ExistsAsync(tgChatId, cancellationToken);
    }
}