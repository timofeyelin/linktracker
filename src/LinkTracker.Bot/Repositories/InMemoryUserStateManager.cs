using System.Collections.Concurrent;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;

namespace LinkTracker.Bot.Repositories;

public class InMemoryUserStateManager : IUserStateManager
{
    private readonly ConcurrentDictionary<long, UserState> _states = new();

    public void SetState(long chatId, UserState state) => _states[chatId] = state;

    public UserState GetState(long chatId) =>
        _states.GetValueOrDefault(chatId, UserState.None);

    public void ClearState(long chatId) => _states.TryRemove(chatId, out _);
}