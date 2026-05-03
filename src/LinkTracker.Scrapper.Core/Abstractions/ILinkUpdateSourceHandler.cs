using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTO;

namespace LinkTracker.Scrapper.Core.Abstractions;

public interface ILinkUpdateSourceHandler
{
    bool CanHandle(Uri uri);

    Task<LinkUpdate[]> GetUpdatesAsync(TrackedLink link, CancellationToken cancellationToken);
}
