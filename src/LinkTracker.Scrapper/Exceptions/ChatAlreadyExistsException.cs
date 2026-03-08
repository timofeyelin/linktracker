namespace LinkTracker.Scrapper.Exceptions;

public class ChatAlreadyExistsException : Exception
{
    public ChatAlreadyExistsException(long chatId)
        : base($"Чат с ID {chatId} уже зарегистрирован.")
    {
    }
}