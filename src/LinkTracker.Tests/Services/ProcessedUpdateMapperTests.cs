using LinkTracker.Bot.Services;
using LinkTracker.Messaging.Contracts;

namespace LinkTracker.Tests.Services;

public class ProcessedUpdateMapperTests
{
    [Fact]
    public void Map_WhenProcessedEventReceived_ShouldCreateBotLinkUpdate()
    {
        var eventId = Guid.NewGuid();
        var processedUpdate = new ProcessedLinkUpdateEvent
        {
            Id = 42,
            Url = "https://github.com/test/repo",
            Description = "Short AI summary",
            TgChatIds = [111L, 222L],
            Priority = UpdatePriorities.High,
            EventId = eventId,
        };

        var result = ProcessedUpdateMapper.Map(processedUpdate);

        Assert.NotNull(result);
        Assert.Equal(processedUpdate.Id, result.Id);
        Assert.Equal(processedUpdate.Url, result.Url);
        Assert.Equal(processedUpdate.Description, result.Description);
        Assert.Equal(processedUpdate.TgChatIds, result.ChatIds);
        Assert.Equal(processedUpdate.Priority, result.Priority);
        Assert.Equal(eventId, result.EventId);
    }

    [Fact]
    public void Format_WhenMappedProcessedEventReceived_ShouldKeepUrlAndDescription()
    {
        var processedUpdate = new ProcessedLinkUpdateEvent
        {
            Id = 43,
            Url = "https://stackoverflow.com/questions/1",
            Description = "Processed description",
            TgChatIds = [333L],
            Priority = UpdatePriorities.High,
            EventId = Guid.NewGuid(),
        };

        var linkUpdate = ProcessedUpdateMapper.Map(processedUpdate);

        Assert.NotNull(linkUpdate);
        var message = UpdateMessageFormatter.Format(linkUpdate);

        Assert.Contains(processedUpdate.Url, message);
        Assert.Contains(processedUpdate.Description, message);
    }
}
