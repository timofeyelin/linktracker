using LinkTracker.Bot.Domain;

namespace LinkTracker.Bot.Abstractions;

public interface IUserStateManager
{
    void SetState(long chatId, UserState state, string? data = null);
    (UserState State, string? Data) GetState(long chatId);
    void ClearState(long chatId);
}