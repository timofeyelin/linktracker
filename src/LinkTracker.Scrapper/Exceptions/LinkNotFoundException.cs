namespace LinkTracker.Scrapper.Exceptions;

public class LinkNotFoundException(string url) : Exception($"Ссылка {url} не найдена в списке отслеживаемых.");