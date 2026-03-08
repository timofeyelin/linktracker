using System.Collections.Concurrent;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;

namespace LinkTracker.Bot.Services;

public class InMemoryUserStateManager : IUserStateManager
{
    private readonly ConcurrentDictionary<long, (UserState State, string? Data)> _states = new();

    public void SetState(long chatId, UserState state, string? data = null)
    {
        _states[chatId] = (state, data);
    }

    public (UserState State, string? Data) GetState(long chatId)
    {
        return _states.TryGetValue(chatId, out var tuple) ? tuple : (UserState.None, null);
    }

    public void ClearState(long chatId)
    {
        _states.TryRemove(chatId, out _);
    }
}