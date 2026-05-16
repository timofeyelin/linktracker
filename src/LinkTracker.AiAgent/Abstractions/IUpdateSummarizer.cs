namespace LinkTracker.AiAgent.Abstractions;

public interface IUpdateSummarizer
{
    Task<string> SummarizeAsync(string text, CancellationToken cancellationToken);
}
