using LinkTracker.Scrapper.Core.DTO;

namespace LinkTracker.Scrapper.Core.Abstractions;

public interface IMessageSender
{
    Task SendAsync(LinkUpdate update, Guid eventId, CancellationToken cancellationToken = default);
}
