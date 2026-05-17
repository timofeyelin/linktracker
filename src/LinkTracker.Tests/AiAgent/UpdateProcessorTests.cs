using LinkTracker.AiAgent.Abstractions;
using LinkTracker.AiAgent.Options;
using LinkTracker.AiAgent.Services;
using LinkTracker.Messaging.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace LinkTracker.Tests.AiAgent;

public class UpdateProcessorTests
{
    [Fact]
    public async Task ProcessAsync_WhenDescriptionExceedsThreshold_ShouldSummarizeDescription()
    {
        var summarizer = Substitute.For<IUpdateSummarizer>();
        var longDescription = new string('a', 101);
        summarizer.SummarizeAsync(longDescription, Arg.Any<CancellationToken>()).Returns(Task.FromResult("Краткое содержание"));
        var processor = CreateProcessor(summarizer, threshold: 100);
        var update = CreateUpdate(longDescription);

        var result = await processor.ProcessAsync(update, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("Краткое содержание", result.Description);
        Assert.Equal(UpdatePriorities.High, result.Priority);
        Assert.Equal(update.EventId, result.EventId);
        _ = summarizer.Received(1).SummarizeAsync(longDescription, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_WhenDescriptionDoesNotExceedThreshold_ShouldKeepOriginalDescription()
    {
        var summarizer = Substitute.For<IUpdateSummarizer>();
        var processor = CreateProcessor(summarizer, threshold: 100);
        var update = CreateUpdate("Короткое, но валидное обновление");

        var result = await processor.ProcessAsync(update, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("Короткое, но валидное обновление", result.Description);
        Assert.Equal(update.Id, result.Id);
        Assert.Equal(update.Url, result.Url);
        Assert.Equal(update.TgChatIds, result.TgChatIds);
        _ = summarizer.DidNotReceiveWithAnyArgs().SummarizeAsync(default!, default);
    }

    private static UpdateProcessor CreateProcessor(IUpdateSummarizer summarizer, int threshold)
    {
        var options = Options.Create(
            new AiAgentOptions
            {
                Filtering = new FilteringOptions
                {
                    StopWords = ["spam"],
                    ExcludedAuthors = ["bot-user"],
                    MinLength = 1,
                },
                Summarization = new SummarizationOptions
                {
                    Threshold = threshold,
                    Model = "test-model",
                },
            }
        );

        return new UpdateProcessor(new UpdateFilter(options), summarizer, options, NullLogger<UpdateProcessor>.Instance);
    }

    private static RawLinkUpdateEvent CreateUpdate(string description)
    {
        return new RawLinkUpdateEvent
        {
            Id = 10,
            Url = "https://stackoverflow.com/questions/1",
            Description = description,
            Author = "real-user",
            TgChatIds = [111L, 222L],
            EventId = Guid.NewGuid(),
        };
    }
}
