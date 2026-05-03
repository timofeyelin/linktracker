namespace LinkTracker.Scrapper.Core.Exceptions;

public class ChatAlreadyExistsException(long chatId) : Exception($"Чат с ID {chatId} уже зарегистрирован.");
