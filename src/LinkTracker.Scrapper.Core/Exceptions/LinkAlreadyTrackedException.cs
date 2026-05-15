namespace LinkTracker.Scrapper.Core.Exceptions;

public class LinkAlreadyTrackedException(string url) : Exception($"Ссылка {url} уже отслеживается в этом чате.");
