using LinkTracker.Scrapper.DTOs;

namespace LinkTracker.Scrapper.Abstractions;

public interface IStackOverflowClient
{
    Task<StackOverflowResponse?> GetQuestionAsync(long questionId, CancellationToken cancellationToken = default);
}