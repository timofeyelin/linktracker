namespace LinkTracker.Scrapper.Core.Exceptions;

public class ChatNotFoundException : Exception
{
    public ChatNotFoundException(long chatId)
        : base($"Чат с ID {chatId} не зарегистрирован в системе.")
    {
        ChatId = chatId;
    }

    public long ChatId { get; }
}