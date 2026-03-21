using System.Collections.Concurrent;
using LinkTracker.Scrapper.Core.Abstractions;

namespace LinkTracker.Scrapper.Repositories;

public class InMemoryTgChatRepository : ITgChatRepository
{
    private readonly ConcurrentDictionary<long, byte> _chats = new();

    public Task<bool> AddAsync(long chatId, CancellationToken cancellationToken)
    {
        return Task.FromResult(_chats.TryAdd(chatId, 0));
    }

    public Task<bool> RemoveAsync(long chatId, CancellationToken cancellationToken)
    {
        return Task.FromResult(_chats.TryRemove(chatId, out _));
    }

    public Task<bool> ExistsAsync(long chatId, CancellationToken cancellationToken)
    {
        return Task.FromResult(_chats.ContainsKey(chatId));
    }
}