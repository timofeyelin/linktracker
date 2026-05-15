using LinkTracker.Scrapper.Core.DTO;

namespace LinkTracker.Scrapper.Core.Abstractions;

public interface IStackOverflowClient
{
    Task<StackOverflowResponse?> GetQuestionAsync(string url, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StackOverflowAnswer>> GetAnswersAsync(string url, DateTimeOffset? since, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StackOverflowComment>> GetQuestionCommentsAsync(string url, DateTimeOffset? since, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StackOverflowComment>> GetAnswersCommentsAsync(IEnumerable<long> answerIds, DateTimeOffset? since, CancellationToken cancellationToken = default);
}
