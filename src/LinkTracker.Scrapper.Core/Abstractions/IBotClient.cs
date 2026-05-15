using LinkTracker.Scrapper.Core.DTO;

namespace LinkTracker.Scrapper.Core.Abstractions;

public interface IBotClient
{
    Task SendUpdateAsync(LinkUpdate update, CancellationToken cancellationToken = default);
}
