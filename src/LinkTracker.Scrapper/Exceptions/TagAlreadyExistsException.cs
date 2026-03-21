namespace LinkTracker.Scrapper.Exceptions;

public class TagAlreadyExistsException : Exception
{
    public TagAlreadyExistsException()
        : base("Такой тег уже существует.")
    {
    }

    public TagAlreadyExistsException(string message)
        : base(message)
    {
    }
}