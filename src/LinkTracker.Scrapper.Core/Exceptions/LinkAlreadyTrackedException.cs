namespace LinkTracker.Scrapper.Core.Exceptions;

public class LinkAlreadyTrackedException : Exception
{
    public LinkAlreadyTrackedException(string url)
        : base($"Ссылка {url} уже отслеживается в этом чате.")
    {
    }
}