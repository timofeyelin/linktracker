namespace LinkTracker.Scrapper.Exceptions;

public class LinkNotFoundException : Exception
{
    public LinkNotFoundException(string url)
        : base($"Ссылка {url} не найдена в списке отслеживаемых.")
    {
    }
}