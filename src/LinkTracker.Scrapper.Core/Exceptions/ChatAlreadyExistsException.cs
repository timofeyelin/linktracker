namespace LinkTracker.Scrapper.Core.Exceptions;

public class ChatAlreadyExistsException : Exception
{
    public ChatAlreadyExistsException(long chatId)
        : base($"Чат с ID {chatId} уже зарегистрирован.")
    {
    }
}