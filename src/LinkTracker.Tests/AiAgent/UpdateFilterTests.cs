using LinkTracker.AiAgent.Models;
using LinkTracker.AiAgent.Options;
using LinkTracker.AiAgent.Services;
using LinkTracker.Messaging.Contracts;
using Microsoft.Extensions.Options;

namespace LinkTracker.Tests.AiAgent;

public class UpdateFilterTests
{
    [Fact]
    public void Check_WhenDescriptionContainsStopWord_ShouldRejectUpdate()
    {
        var filter = CreateFilter(stopWords: ["spam"]);
        var update = CreateUpdate(description: "Полезное обновление, но внутри есть spam.");

        var result = filter.Check(update);

        AssertRejected(result);
    }

    [Fact]
    public void Check_WhenAuthorIsExcluded_ShouldRejectUpdate()
    {
        var filter = CreateFilter(excludedAuthors: ["bot-user"]);
        var update = CreateUpdate(author: "BOT-USER");

        var result = filter.Check(update);

        AssertRejected(result);
    }

    [Fact]
    public void Check_WhenDescriptionIsShorterThanMinLength_ShouldRejectUpdate()
    {
        var filter = CreateFilter(minLength: 20);
        var update = CreateUpdate(description: "short");

        var result = filter.Check(update);

        AssertRejected(result);
    }

    [Fact]
    public void Check_WhenUpdateMatchesFilteringRules_ShouldAllowUpdate()
    {
        var filter = CreateFilter(stopWords: ["spam"], excludedAuthors: ["bot-user"], minLength: 10);
        var update = CreateUpdate(description: "Достаточно длинное полезное обновление.", author: "real-user");

        var result = filter.Check(update);

        Assert.True(result.IsAllowed);
        Assert.Null(result.Reason);
    }

    private static UpdateFilter CreateFilter(string[]? stopWords = null, string[]? excludedAuthors = null, int minLength = 1)
    {
        return new UpdateFilter(
            Options.Create(
                new AiAgentOptions
                {
                    Filtering = new FilteringOptions
                    {
                        StopWords = stopWords ?? [],
                        ExcludedAuthors = excludedAuthors ?? [],
                        MinLength = minLength,
                    },
                }
            )
        );
    }

    private static RawLinkUpdateEvent CreateUpdate(string description = "Достаточно длинное обновление", string author = "real-user")
    {
        return new RawLinkUpdateEvent
        {
            Id = 1,
            Url = "https://github.com/test/repo",
            Description = description,
            Author = author,
            TgChatIds = [123L],
            EventId = Guid.NewGuid(),
        };
    }

    private static void AssertRejected(FilterResult result)
    {
        Assert.False(result.IsAllowed);
        Assert.False(string.IsNullOrWhiteSpace(result.Reason));
    }
}
