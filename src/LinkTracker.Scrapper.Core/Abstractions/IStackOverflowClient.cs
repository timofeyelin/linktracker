using LinkTracker.Scrapper.Core.DTO;

namespace LinkTracker.Scrapper.Core.Abstractions;

public interface IStackOverflowClient
{
    Task<StackOverflowResponse?> GetQuestionAsync(string url, CancellationToken cancellationToken = default);
}