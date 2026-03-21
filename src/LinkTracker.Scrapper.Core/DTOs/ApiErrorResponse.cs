namespace LinkTracker.Scrapper.Core.DTOs;

public record ApiErrorResponse
{
    public string Description { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string ExceptionName { get; set; } = string.Empty;
    public string ExceptionMessage { get; set; } = string.Empty;
    public List<string> Stacktrace { get; set; } = new();
}