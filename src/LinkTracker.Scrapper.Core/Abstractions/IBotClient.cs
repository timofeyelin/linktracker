using LinkTracker.Scrapper.Core.DTOs;

namespace LinkTracker.Scrapper.Core.Abstractions;

public interface IBotClient
{
    Task SendUpdateAsync(LinkUpdate update, CancellationToken cancellationToken = default);
}