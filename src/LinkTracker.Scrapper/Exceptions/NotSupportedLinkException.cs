namespace LinkTracker.Scrapper.Exceptions;

public class NotSupportedLinkException(string url) : Exception($"Ссылка {url} не поддерживается. Разрешены только GitHub и StackOverflow.");
