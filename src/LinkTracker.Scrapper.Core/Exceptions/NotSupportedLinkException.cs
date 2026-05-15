namespace LinkTracker.Scrapper.Core.Exceptions;

public class NotSupportedLinkException(string url) : Exception($"Ссылка {url} не поддерживается. Разрешены только GitHub и StackOverflow.");
