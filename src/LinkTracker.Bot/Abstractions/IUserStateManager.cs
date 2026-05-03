using LinkTracker.Bot.Domain;

namespace LinkTracker.Bot.Abstractions;

public interface IUserStateManager
{
    void SetState(long chatId, UserState state);

    void SetState<T>(long chatId, UserState state, T data);

    (UserState State, T? Data) GetState<T>(long chatId);

    UserState GetState(long chatId);

    void ClearState(long chatId);
}
