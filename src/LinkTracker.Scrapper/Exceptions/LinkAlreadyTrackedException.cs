namespace LinkTracker.Scrapper.Exceptions;

public class LinkAlreadyTrackedException(string url) : Exception($"Ссылка {url} уже отслеживается в этом чате.");