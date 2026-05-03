using System.Collections.Concurrent;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;

namespace LinkTracker.Bot.Services;

public class InMemoryUserStateManager : IUserStateManager
{
    private readonly ConcurrentDictionary<long, (UserState State, object? Data)> _states = new();

    public void SetState(long chatId, UserState state)
    {
        _states[chatId] = (state, null);
    }

    public void SetState<T>(long chatId, UserState state, T data)
    {
        _states[chatId] = (state, data);
    }

    public (UserState State, T? Data) GetState<T>(long chatId)
    {
        if (_states.TryGetValue(chatId, out var tuple))
        {
            if (tuple.Data is T typedData)
            {
                return (tuple.State, typedData);
            }

            return (tuple.State, default);
        }

        return (UserState.None, default);
    }

    public UserState GetState(long chatId)
    {
        return _states.TryGetValue(chatId, out var tuple) ? tuple.State : UserState.None;
    }

    public void ClearState(long chatId)
    {
        _states.TryRemove(chatId, out _);
    }
}
