using LinkTracker.Scrapper.DTO;

namespace LinkTracker.Scrapper.Abstractions;

public interface IStackOverflowClient
{
    Task<StackOverflowResponse?> GetQuestionAsync(string url, CancellationToken cancellationToken = default);
}