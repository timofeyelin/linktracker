using Confluent.Kafka;
using LinkTracker.AiAgent.Abstractions;
using LinkTracker.AiAgent.Options;
using LinkTracker.AiAgent.Services;
using LinkTracker.Messaging.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace LinkTracker.Tests.AiAgent;

public class GroupedUpdatePublisherTests
{
    [Fact]
    public async Task FlushAsync_WhenMultipleUpdatesForSameChat_ShouldPublishNumberedGroupWithMaxPriority()
    {
        var sent = new List<ProcessedLinkUpdateEvent>();
        var publisher = CreatePublisher(sent);

        await publisher.PublishAsync(
            CreateUpdate(1, "https://github.com/test/repo", "critical security update", UpdatePriorities.High),
            originalHeaders: null,
            sourceOffset: CreateSourceOffset(0),
            sourceKey: "1",
            sourcePayload: "raw-1",
            CancellationToken.None
        );
        await publisher.PublishAsync(
            CreateUpdate(2, "https://stackoverflow.com/questions/1", "fix typo in readme", UpdatePriorities.Low),
            originalHeaders: null,
            sourceOffset: CreateSourceOffset(1),
            sourceKey: "2",
            sourcePayload: "raw-2",
            CancellationToken.None
        );

        var completedOffsets = await publisher.FlushAsync(CancellationToken.None);

        var grouped = Assert.Single(sent);
        Assert.Equal([111L], grouped.TgChatIds);
        Assert.Equal(UpdatePriorities.High, grouped.Priority);
        Assert.Contains("1. https://github.com/test/repo: critical security update", grouped.Description);
        Assert.Contains("2. https://stackoverflow.com/questions/1: fix typo in readme", grouped.Description);
        Assert.Equal([0L, 1L], completedOffsets.Select(offset => offset.Offset.Value));
    }

    [Fact]
    public async Task FlushAsync_WhenSingleUpdateForChat_ShouldPublishOriginalDescription()
    {
        var sent = new List<ProcessedLinkUpdateEvent>();
        var publisher = CreatePublisher(sent);
        var update = CreateUpdate(1, "https://github.com/test/repo", "single medium update", UpdatePriorities.Medium);

        var sourceOffset = CreateSourceOffset(0);
        await publisher.PublishAsync(update, originalHeaders: null, sourceOffset, sourceKey: "1", sourcePayload: "raw-1", CancellationToken.None);
        var completedOffsets = await publisher.FlushAsync(CancellationToken.None);

        var published = Assert.Single(sent);
        Assert.Equal(update.Id, published.Id);
        Assert.Equal(update.Url, published.Url);
        Assert.Equal(update.Description, published.Description);
        Assert.Equal([111L], published.TgChatIds);
        Assert.Equal(UpdatePriorities.Medium, published.Priority);
        Assert.Equal([sourceOffset.Offset.Value], completedOffsets.Select(offset => offset.Offset.Value));
    }

    [Fact]
    public async Task FlushAsync_WhenSingleUpdateHasMultipleChats_ShouldPublishOneOriginalMessage()
    {
        var sent = new List<ProcessedLinkUpdateEvent>();
        var publisher = CreatePublisher(sent);
        var eventId = Guid.NewGuid();
        var update = CreateUpdate(1, "https://github.com/test/repo", "single medium update", UpdatePriorities.Medium, [111L, 222L], eventId);
        var sourceOffset = CreateSourceOffset(0);

        await publisher.PublishAsync(update, originalHeaders: null, sourceOffset, sourceKey: "1", sourcePayload: "raw-1", CancellationToken.None);
        var completedOffsets = await publisher.FlushAsync(CancellationToken.None);

        var published = Assert.Single(sent);
        Assert.Equal(update.Id, published.Id);
        Assert.Equal(update.Url, published.Url);
        Assert.Equal(update.Description, published.Description);
        Assert.Equal([111L, 222L], published.TgChatIds);
        Assert.Equal(UpdatePriorities.Medium, published.Priority);
        Assert.Equal(eventId, published.EventId);
        Assert.DoesNotContain("1.", published.Description);
        Assert.Equal([sourceOffset.Offset.Value], completedOffsets.Select(offset => offset.Offset.Value));
    }

    [Fact]
    public async Task FlushAsync_WhenMultipleUpdatesHaveSameChats_ShouldPublishOneGroupedMessageForAllChats()
    {
        var sent = new List<ProcessedLinkUpdateEvent>();
        var publisher = CreatePublisher(sent);

        await publisher.PublishAsync(
            CreateUpdate(1, "https://github.com/test/repo", "critical security update", UpdatePriorities.High, [111L, 222L]),
            originalHeaders: null,
            sourceOffset: CreateSourceOffset(0),
            sourceKey: "1",
            sourcePayload: "raw-1",
            CancellationToken.None
        );
        await publisher.PublishAsync(
            CreateUpdate(2, "https://stackoverflow.com/questions/1", "fix typo in readme", UpdatePriorities.Low, [111L, 222L]),
            originalHeaders: null,
            sourceOffset: CreateSourceOffset(1),
            sourceKey: "2",
            sourcePayload: "raw-2",
            CancellationToken.None
        );

        var completedOffsets = await publisher.FlushAsync(CancellationToken.None);

        var grouped = Assert.Single(sent);
        Assert.Equal([111L, 222L], grouped.TgChatIds);
        Assert.Equal(UpdatePriorities.High, grouped.Priority);
        Assert.Contains("1. https://github.com/test/repo: critical security update", grouped.Description);
        Assert.Contains("2. https://stackoverflow.com/questions/1: fix typo in readme", grouped.Description);
        Assert.Equal([0L, 1L], completedOffsets.Select(offset => offset.Offset.Value));
    }

    [Fact]
    public async Task FlushAsync_WhenProducerFails_ShouldKeepGroupForRetry()
    {
        var sent = new List<ProcessedLinkUpdateEvent>();
        var producer = Substitute.For<IProcessedUpdateProducer>();
        var sendAttempts = 0;
        producer
            .SendAsync(Arg.Any<ProcessedLinkUpdateEvent>(), Arg.Any<Headers?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                sendAttempts++;
                if (sendAttempts == 1)
                {
                    throw new InvalidOperationException("transient produce error");
                }

                sent.Add(call.ArgAt<ProcessedLinkUpdateEvent>(0));
                return Task.CompletedTask;
            });

        var publisher = CreatePublisher(producer);
        var sourceOffset = CreateSourceOffset(0);
        await publisher.PublishAsync(
            CreateUpdate(1, "https://github.com/test/repo", "single medium update", UpdatePriorities.Medium),
            originalHeaders: null,
            sourceOffset,
            sourceKey: "1",
            sourcePayload: "raw-1",
            CancellationToken.None
        );

        await Assert.ThrowsAsync<InvalidOperationException>(() => publisher.FlushAsync(CancellationToken.None));
        var completedOffsets = await publisher.FlushAsync(CancellationToken.None);

        var published = Assert.Single(sent);
        Assert.Equal(2, sendAttempts);
        Assert.Equal(1, published.Id);
        Assert.Equal([sourceOffset.Offset.Value], completedOffsets.Select(offset => offset.Offset.Value));
    }

    [Fact]
    public async Task DiscardDue_WhenMultiChatUpdateGroupFails_ShouldDiscardSourceFromAllChatGroups()
    {
        var sent = new List<ProcessedLinkUpdateEvent>();
        var publisher = CreatePublisher(sent, windowMs: 0);
        var sourceOffset = CreateSourceOffset(0);

        await publisher.PublishAsync(
            CreateUpdate(1, "https://github.com/test/repo", "single medium update", UpdatePriorities.Medium, [111L, 222L]),
            originalHeaders: null,
            sourceOffset,
            sourceKey: "1",
            sourcePayload: "raw-1",
            CancellationToken.None
        );

        var discardedUpdates = publisher.DiscardDue();
        var completedOffsets = await publisher.FlushAsync(CancellationToken.None);

        var discarded = Assert.Single(discardedUpdates);
        Assert.Equal("1", discarded.Key);
        Assert.Equal("raw-1", discarded.Payload);
        Assert.Equal(sourceOffset, discarded.SourceOffset);
        Assert.Empty(sent);
        Assert.Empty(completedOffsets);
    }

    private static GroupedUpdatePublisher CreatePublisher(List<ProcessedLinkUpdateEvent> sent, int windowMs = 30_000)
    {
        var producer = Substitute.For<IProcessedUpdateProducer>();
        producer
            .SendAsync(Arg.Do<ProcessedLinkUpdateEvent>(sent.Add), Arg.Any<Headers?>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        return CreatePublisher(producer, windowMs);
    }

    private static GroupedUpdatePublisher CreatePublisher(IProcessedUpdateProducer producer, int windowMs = 30_000)
    {
        var options = Options.Create(new AiAgentOptions { Grouping = new GroupingOptions { WindowMs = windowMs } });

        return new GroupedUpdatePublisher(options, producer, NullLogger<GroupedUpdatePublisher>.Instance);
    }

    private static ProcessedLinkUpdateEvent CreateUpdate(long id, string url, string description, string priority, long[]? tgChatIds = null, Guid? eventId = null)
    {
        return new ProcessedLinkUpdateEvent
        {
            Id = id,
            Url = url,
            Description = description,
            TgChatIds = tgChatIds ?? [111L],
            Priority = priority,
            EventId = eventId ?? Guid.NewGuid(),
        };
    }

    private static TopicPartitionOffset CreateSourceOffset(long offset)
    {
        return new TopicPartitionOffset(new TopicPartition("link.raw-updates-test", new Partition(0)), new Offset(offset));
    }
}
