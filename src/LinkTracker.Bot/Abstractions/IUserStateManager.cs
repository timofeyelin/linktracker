using LinkTracker.Bot.Domain;

namespace LinkTracker.Bot.Abstractions;

public interface IUserStateManager
{
    void SetState(long chatId, UserState state);
    UserState GetState(long chatId);
    void ClearState(long chatId);
}