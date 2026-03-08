using LinkTracker.Scrapper.DTOs;

namespace LinkTracker.Scrapper.Abstractions;

public interface IBotClient
{
    Task SendUpdateAsync(LinkUpdate update, CancellationToken cancellationToken = default);
}