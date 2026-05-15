using System.Threading.Channels;

namespace LinkTracker.Bot.Services;

public record NotificationMessage(long ChatId, string MessageText);

public class NotificationQueue
{
    private readonly Channel<NotificationMessage> _channel = Channel.CreateUnbounded<NotificationMessage>();

    public ChannelReader<NotificationMessage> Reader => _channel.Reader;

    public virtual async ValueTask EnqueueAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        await _channel.Writer.WriteAsync(message, cancellationToken);
    }
}
