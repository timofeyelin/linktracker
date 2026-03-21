using LinkTracker.Scrapper.Core.DTOs;

namespace LinkTracker.Scrapper.Core.Abstractions;

public interface IStackOverflowClient
{
    Task<StackOverflowResponse?> GetQuestionAsync(long questionId, CancellationToken cancellationToken = default);
}