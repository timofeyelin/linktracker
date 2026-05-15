namespace LinkTracker.Scrapper.Core.Exceptions;

public class ChatNotFoundException(long chatId) : Exception($"Чат с ID {chatId} не зарегистрирован в системе.")
{
    public long ChatId { get; } = chatId;
}
