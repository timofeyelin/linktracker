namespace LinkTracker.Scrapper.Exceptions;

public class ChatNotFoundException : Exception
{
    public long ChatId { get; }

    public ChatNotFoundException(long chatId) 
        : base($"Чат с ID {chatId} не зарегистрирован в системе.")
    {
        ChatId = chatId;
    }
}