using System.Text.Json;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Options;
using LinkTracker.Scrapper.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Quartz;

namespace LinkTracker.Tests.Services;

public class LinkUpdaterJobTests
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly IJobExecutionContext _contextMock;
    private readonly IGithubClient _githubClientMock;
    private readonly LinkUpdaterJob _job;
    private readonly ILinkRepository _linkRepositoryMock;
    private readonly ILinkService _linkServiceMock;
    private readonly ILogger<LinkUpdaterJob> _loggerMock;
    private readonly IMessageSender _messageSenderMock;
    private readonly IOutboxRepository _outboxRepositoryMock;
    private readonly IStackOverflowClient _stackOverflowClientMock;
    private readonly IUnitOfWork _unitOfWorkMock;

    public LinkUpdaterJobTests()
    {
        _loggerMock = Substitute.For<ILogger<LinkUpdaterJob>>();
        _linkServiceMock = Substitute.For<ILinkService>();
        _githubClientMock = Substitute.For<IGithubClient>();
        _stackOverflowClientMock = Substitute.For<IStackOverflowClient>();
        _messageSenderMock = Substitute.For<IMessageSender>();
        _contextMock = Substitute.For<IJobExecutionContext>();

        _unitOfWorkMock = Substitute.For<IUnitOfWork>();
        _outboxRepositoryMock = Substitute.For<IOutboxRepository>();
        _linkRepositoryMock = Substitute.For<ILinkRepository>();
        _unitOfWorkMock.Outboxes.Returns(_outboxRepositoryMock);
        _unitOfWorkMock.Links.Returns(_linkRepositoryMock);

        _contextMock.CancellationToken.Returns(CancellationToken.None);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => _linkServiceMock);
        services.AddScoped(_ => _githubClientMock);
        services.AddScoped(_ => _stackOverflowClientMock);
        services.AddScoped(_ => _messageSenderMock);
        services.AddScoped(_ => _unitOfWorkMock);
        services.AddScoped<ILinkUpdateSourceHandler, GithubLinkUpdateSourceHandler>();
        services.AddScoped<ILinkUpdateSourceHandler, StackOverflowLinkUpdateSourceHandler>();
        var provider = services.BuildServiceProvider();
        var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();

        _job = new LinkUpdaterJob(_loggerMock, scopeFactory, Options.Create(new SchedulerOptions { BatchSize = 50, Interval = TimeSpan.FromSeconds(10) }), Options.Create(new ScrapperOptions { NotificationType = NotificationTransport.Kafka }));
    }

    [Fact]
    public async Task Execute_WhenNewIssueFound_ShouldSaveUpdateOnlyForTrackedUsers()
    {
        var link1 = new LinkForUpdate
        {
            Id = 1,
            Url = "https://github.com/user/repo1",
            LastUpdatedAt = DateTimeOffset.MinValue,
            Subscriptions = [new SubscriptionJsonDto { ChatId = 111 }],
        };
        var link2 = new LinkForUpdate
        {
            Id = 2,
            Url = "https://github.com/user/repo2",
            LastUpdatedAt = DateTimeOffset.MinValue,
            Subscriptions = [new SubscriptionJsonDto { ChatId = 222 }],
        };

        _linkServiceMock.GetLinksForUpdateAsync(Arg.Any<int>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns([link1, link2]);
        _githubClientMock.GetIssuesAsync("https://github.com/user/repo1", Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>()).Returns([CreateIssue("New Issue", "author1", "Some issue body", "https://github.com/user/repo1/issues/1")]);
        _githubClientMock.GetIssuesAsync("https://github.com/user/repo2", Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>()).Returns([]);

        await _job.Execute(_contextMock);

        await _outboxRepositoryMock.Received(1).AddAsync(Arg.Any<OutboxMessage>(), Arg.Any<CancellationToken>());
        await _outboxRepositoryMock.Received().AddAsync(Arg.Is<OutboxMessage>(o => o.Payload.Contains("111") && !o.Payload.Contains("222") && o.Payload.Contains("New Issue")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenNewPullRequestFound_ShouldMentionPullRequest()
    {
        var link = new LinkForUpdate
        {
            Id = 1,
            Url = "https://github.com/user/repo1",
            LastUpdatedAt = DateTimeOffset.MinValue,
            Subscriptions = [new SubscriptionJsonDto { ChatId = 111 }],
        };

        _linkServiceMock.GetLinksForUpdateAsync(Arg.Any<int>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns([link]);
        _githubClientMock.GetIssuesAsync("https://github.com/user/repo1", Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>()).Returns([CreateIssue("New PR", "dev", "PR description", "https://github.com/user/repo1/pull/1", isPullRequest: true)]);

        await _job.Execute(_contextMock);

        await _outboxRepositoryMock.Received(1).AddAsync(Arg.Is<OutboxMessage>(o => o.Payload.Contains("Pull Request") && o.Payload.Contains("New PR")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenSameLinkTrackedBySeveralChats_ShouldNotifyAllChats()
    {
        var link = new LinkForUpdate
        {
            Id = 1,
            Url = "https://github.com/user/repo1",
            LastUpdatedAt = DateTimeOffset.MinValue,
            Subscriptions = [new SubscriptionJsonDto { ChatId = 111 }, new SubscriptionJsonDto { ChatId = 222 }],
        };

        _linkServiceMock.GetLinksForUpdateAsync(Arg.Any<int>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns([link]);
        _githubClientMock.GetIssuesAsync("https://github.com/user/repo1", Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>()).Returns([CreateIssue("Shared Issue", "author", "Issue body", "https://github.com/user/repo1/issues/1")]);

        await _job.Execute(_contextMock);

        await _outboxRepositoryMock.Received(1).AddAsync(Arg.Is<OutboxMessage>(o => o.Payload.Contains("111") && o.Payload.Contains("222")), Arg.Any<CancellationToken>());
        await _linkRepositoryMock.Received(1).UpdateLinkLastUpdatedAsync(1, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenApiClientThrowsException_ShouldSaveErrorReportAndContinueProcessing()
    {
        var badLink = new LinkForUpdate
        {
            Id = 1,
            Url = "https://github.com/bad/repo",
            LastUpdatedAt = DateTimeOffset.MinValue,
            Subscriptions = [new SubscriptionJsonDto { ChatId = 111 }],
        };
        var goodLink = new LinkForUpdate
        {
            Id = 2,
            Url = "https://github.com/good/repo",
            LastUpdatedAt = DateTimeOffset.MinValue,
            Subscriptions = [new SubscriptionJsonDto { ChatId = 222 }],
        };

        _linkServiceMock.GetLinksForUpdateAsync(Arg.Any<int>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns([badLink, goodLink]);
        _githubClientMock.GetIssuesAsync("https://github.com/bad/repo", Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("500"));
        _githubClientMock.GetIssuesAsync("https://github.com/good/repo", Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>()).Returns([CreateIssue("Good Issue", "user1", "Good issue", "https://github.com/good/repo/issues/1")]);

        var exception = await Record.ExceptionAsync(() => _job.Execute(_contextMock));

        Assert.Null(exception);
        await _outboxRepositoryMock.Received(1).AddAsync(Arg.Is<OutboxMessage>(o => IsSystemReportForFailedLink(o)), Arg.Any<CancellationToken>());
        await _outboxRepositoryMock.Received(1).AddAsync(Arg.Is<OutboxMessage>(o => o.Payload.Contains("Good Issue")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenNewStackOverflowAnswerFound_ShouldSaveUpdate()
    {
        var link = new LinkForUpdate
        {
            Id = 1,
            Url = "https://stackoverflow.com/questions/12345",
            LastUpdatedAt = DateTimeOffset.MinValue,
            Subscriptions = [new SubscriptionJsonDto { ChatId = 111 }],
        };
        var now = DateTimeOffset.UtcNow;

        _linkServiceMock.GetLinksForUpdateAsync(Arg.Any<int>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns([link]);
        _stackOverflowClientMock
            .GetAnswersAsync("https://stackoverflow.com/questions/12345", Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns([
                new StackOverflowAnswer
                {
                    Owner = new StackOverflowOwner { DisplayName = "AnswerAuthor" },
                    CreationDate = now.ToUnixTimeSeconds(),
                    BodyMarkdown = "This is the answer",
                },
            ]);
        _stackOverflowClientMock
            .GetQuestionAsync("https://stackoverflow.com/questions/12345", Arg.Any<CancellationToken>())
            .Returns(
                new StackOverflowResponse
                {
                    Items =
                    [
                        new StackOverflowQuestion
                        {
                            Title = "How to test ef?",
                            QuestionId = 12345,
                            LastActivityDate = now.ToUnixTimeSeconds(),
                        },
                    ],
                }
            );

        await _job.Execute(_contextMock);

        await _outboxRepositoryMock.Received(1).AddAsync(Arg.Is<OutboxMessage>(o => o.Payload.Contains("How to test ef?") && o.Payload.Contains("AnswerAuthor")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenBodyExceeds200Chars_ShouldTruncatePreviewToMaxLength()
    {
        var link = new LinkForUpdate
        {
            Id = 1,
            Url = "https://github.com/user/repo",
            LastUpdatedAt = DateTimeOffset.MinValue,
            Subscriptions = [new SubscriptionJsonDto { ChatId = 111 }],
        };
        var longBody = new string('a', 300);

        _linkServiceMock.GetLinksForUpdateAsync(Arg.Any<int>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns([link]);
        _githubClientMock.GetIssuesAsync("https://github.com/user/repo", Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>()).Returns([CreateIssue("Long Issue", "author", longBody, "https://github.com/user/repo/issues/1")]);

        await _job.Execute(_contextMock);

        await _outboxRepositoryMock.Received(1).AddAsync(Arg.Is<OutboxMessage>(o => o.Payload.Contains("...") && !o.Payload.Contains(new string('a', 300))), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenOldIssueNotSinceLastCheck_ShouldNotSaveUpdate()
    {
        var link = new LinkForUpdate
        {
            Id = 1,
            Url = "https://github.com/user/repo",
            LastUpdatedAt = DateTimeOffset.UtcNow.AddHours(-1),
            Subscriptions = [new SubscriptionJsonDto { ChatId = 111 }],
        };

        _linkServiceMock.GetLinksForUpdateAsync(Arg.Any<int>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns([link]);
        _githubClientMock.GetIssuesAsync("https://github.com/user/repo", Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([CreateIssue("Old Issue", "author", "Old issue", "https://github.com/user/repo/issues/1", DateTimeOffset.UtcNow.AddHours(-2))]);

        await _job.Execute(_contextMock);

        await _outboxRepositoryMock.DidNotReceive().AddAsync(Arg.Any<OutboxMessage>(), Arg.Any<CancellationToken>());
        await _linkRepositoryMock.Received(1).UpdateLinkCheckedAtAsync(1, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenLastCheckedAtExists_ShouldPassItAsApiThreshold()
    {
        var lastCheckedAt = DateTimeOffset.UtcNow.AddHours(-3);
        var link = new LinkForUpdate
        {
            Id = 1,
            Url = "https://github.com/user/repo",
            LastUpdatedAt = DateTimeOffset.MinValue,
            LastCheckedAt = lastCheckedAt,
            Subscriptions = [new SubscriptionJsonDto { ChatId = 111 }],
        };

        _linkServiceMock.GetLinksForUpdateAsync(Arg.Any<int>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns([link]);
        _githubClientMock.GetIssuesAsync("https://github.com/user/repo", lastCheckedAt, Arg.Any<CancellationToken>()).Returns([]);

        await _job.Execute(_contextMock);

        await _githubClientMock.Received(1).GetIssuesAsync("https://github.com/user/repo", lastCheckedAt, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_ShouldUseConfiguredBatchSize()
    {
        _linkServiceMock.GetLinksForUpdateAsync(Arg.Any<int>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns([]);

        await _job.Execute(_contextMock);

        await _linkServiceMock.Received(1).GetLinksForUpdateAsync(50, Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenNewStackOverflowCommentFound_ShouldSaveUpdate()
    {
        var fakeUrl = "https://stackoverflow.com/questions/12345/sample-question";
        var link = new LinkForUpdate
        {
            Id = 1,
            Url = fakeUrl,
            LastUpdatedAt = DateTimeOffset.UtcNow.AddHours(-2),
            Subscriptions = [new SubscriptionJsonDto { ChatId = 111 }],
        };
        var newComment = new StackOverflowComment
        {
            CommentId = 777,
            CreationDate = DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeSeconds(),
            BodyMarkdown = "New test comment",
            Owner = new StackOverflowOwner { DisplayName = "AwesomeUser" },
        };

        _linkServiceMock.GetLinksForUpdateAsync(Arg.Any<int>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns([link]);
        _stackOverflowClientMock.GetQuestionCommentsAsync(fakeUrl, Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>()).Returns([newComment]);
        _stackOverflowClientMock.GetAnswersAsync(fakeUrl, Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>()).Returns([]);

        await _job.Execute(_contextMock);

        await _outboxRepositoryMock
            .Received(1)
            .AddAsync(Arg.Is<OutboxMessage>(o => Deserialize(o.Payload).Url == fakeUrl && Deserialize(o.Payload).ChatIds.Contains(111) && Deserialize(o.Payload).Description.Contains("New test comment") && Deserialize(o.Payload).Description.Contains("AwesomeUser")), Arg.Any<CancellationToken>());
    }

    private static GithubIssueResponse CreateIssue(string title, string author, string body, string htmlUrl, DateTimeOffset? createdAt = null, bool isPullRequest = false)
    {
        return new GithubIssueResponse
        {
            Title = title,
            User = new GithubUser { Login = author },
            CreatedAt = createdAt ?? DateTimeOffset.UtcNow,
            Body = body,
            HtmlUrl = htmlUrl,
            PullRequest = isPullRequest ? new object() : null,
        };
    }

    private static LinkUpdate Deserialize(string payload)
    {
        return JsonSerializer.Deserialize<LinkUpdate>(payload, JsonOptions)!;
    }

    private static bool IsSystemReportForFailedLink(OutboxMessage outboxMessage)
    {
        var update = Deserialize(outboxMessage.Payload);

        return update.Url == "link-tracker://system-report" && update.ChatIds.Contains(111) && update.Description.Contains("https://github.com/bad/repo");
    }
}
