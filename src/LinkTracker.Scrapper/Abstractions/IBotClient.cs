using LinkTracker.Scrapper.DTO;

namespace LinkTracker.Scrapper.Abstractions;

public interface IBotClient
{
    Task SendUpdateAsync(LinkUpdate update, CancellationToken cancellationToken = default);
}