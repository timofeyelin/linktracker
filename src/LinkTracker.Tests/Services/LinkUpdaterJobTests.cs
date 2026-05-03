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

        _job = new LinkUpdaterJob(_loggerMock, scopeFactory, Options.Create(new SchedulerOptions { BatchSize = 50, Interval = TimeSpan.FromSeconds(10) }));
    }

    [Fact]
    public async Task Execute_WhenNewIssueFound_ShouldSendUpdateOnlyToTrackedUsers()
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

        _githubClientMock
            .GetIssuesAsync("https://github.com/user/repo1", null, Arg.Any<CancellationToken>())
            .Returns([
                new GithubIssueResponse
                {
                    Title = "New Issue",
                    User = new GithubUser { Login = "author1" },
                    CreatedAt = DateTimeOffset.UtcNow,
                    Body = "Some issue body",
                    HtmlUrl = "https://github.com/user/repo1/issues/1",
                },
            ]);

        _githubClientMock.GetIssuesAsync("https://github.com/user/repo2", null, Arg.Any<CancellationToken>()).Returns([]);

        await _job.Execute(_contextMock);

        await _outboxRepositoryMock.Received(1).AddAsync(Arg.Any<OutboxMessage>(), Arg.Any<CancellationToken>());

        await _outboxRepositoryMock.Received().AddAsync(Arg.Is<OutboxMessage>(o => o.Payload.Contains("111") && !o.Payload.Contains("222") && o.Payload.Contains("New Issue")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenNewPullRequestFound_ShouldSendUpdateWithPREventType()
    {
        var link = new LinkForUpdate
        {
            Id = 1,
            Url = "https://github.com/user/repo1",
            LastUpdatedAt = DateTimeOffset.MinValue,
            Subscriptions = [new SubscriptionJsonDto { ChatId = 111 }],
        };

        _linkServiceMock.GetLinksForUpdateAsync(Arg.Any<int>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns([link]);

        _githubClientMock
            .GetIssuesAsync("https://github.com/user/repo1", null, Arg.Any<CancellationToken>())
            .Returns([
                new GithubIssueResponse
                {
                    Title = "New PR",
                    User = new GithubUser { Login = "dev" },
                    CreatedAt = DateTimeOffset.UtcNow,
                    Body = "PR description",
                    HtmlUrl = "https://github.com/user/repo1/pull/1",
                    PullRequest = new object(),
                },
            ]);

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

        _githubClientMock
            .GetIssuesAsync("https://github.com/user/repo1", null, Arg.Any<CancellationToken>())
            .Returns([
                new GithubIssueResponse
                {
                    Title = "Shared Issue",
                    User = new GithubUser { Login = "author" },
                    CreatedAt = DateTimeOffset.UtcNow,
                    Body = "Issue body",
                    HtmlUrl = "https://github.com/user/repo1/issues/1",
                },
            ]);

        await _job.Execute(_contextMock);

        await _outboxRepositoryMock.Received(1).AddAsync(Arg.Is<OutboxMessage>(o => o.Payload.Contains("111") && o.Payload.Contains("222")), Arg.Any<CancellationToken>());

        await _linkRepositoryMock.Received(1).UpdateLinkLastUpdatedAsync(1, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenApiClientThrowsException_ShouldNotCrashAndContinueProcessing()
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

        _githubClientMock.GetIssuesAsync("https://github.com/bad/repo", null, Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("Response status code does not indicate success: 500 (Internal Server Error)."));

        _githubClientMock
            .GetIssuesAsync("https://github.com/good/repo", null, Arg.Any<CancellationToken>())
            .Returns([
                new GithubIssueResponse
                {
                    Title = "Good Issue",
                    User = new GithubUser { Login = "user1" },
                    CreatedAt = DateTimeOffset.UtcNow,
                    Body = "Good issue",
                    HtmlUrl = "https://github.com/good/repo/issues/1",
                },
            ]);

        var exception = await Record.ExceptionAsync(() => _job.Execute(_contextMock));

        Assert.Null(exception);

        await _messageSenderMock.Received(1).SendAsync(Arg.Is<LinkUpdate>(update => update.Url == "System Report" && update.ChatIds.Contains(111) && update.Description.Contains("Не удалось проверить некоторые ссылки")), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenNewStackOverflowAnswerFound_ShouldSendUpdate()
    {
        var link = new LinkForUpdate
        {
            Id = 1,
            Url = "https://stackoverflow.com/questions/12345",
            LastUpdatedAt = DateTimeOffset.MinValue,
            Subscriptions = [new SubscriptionJsonDto { ChatId = 111 }],
        };

        _linkServiceMock.GetLinksForUpdateAsync(Arg.Any<int>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns([link]);

        var now = DateTimeOffset.UtcNow;
        _stackOverflowClientMock
            .GetAnswersAsync("https://stackoverflow.com/questions/12345", null, Arg.Any<CancellationToken>())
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
    public async Task Execute_WhenBodyExceeds200Chars_ShouldTruncatePreview()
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

        _githubClientMock
            .GetIssuesAsync("https://github.com/user/repo", null, Arg.Any<CancellationToken>())
            .Returns([
                new GithubIssueResponse
                {
                    Title = "Long Issue",
                    User = new GithubUser { Login = "author" },
                    CreatedAt = DateTimeOffset.UtcNow,
                    Body = longBody,
                    HtmlUrl = "https://github.com/user/repo/issues/1",
                },
            ]);

        await _job.Execute(_contextMock);

        await _outboxRepositoryMock.Received(1).AddAsync(Arg.Is<OutboxMessage>(o => o.Payload.Contains("...") && !o.Payload.Contains(new string('a', 300))), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenOldIssueNotSinceLastCheck_ShouldNotSendUpdate()
    {
        var link = new LinkForUpdate
        {
            Id = 1,
            Url = "https://github.com/user/repo",
            LastUpdatedAt = DateTimeOffset.UtcNow.AddHours(-1),
            Subscriptions = [new SubscriptionJsonDto { ChatId = 111 }],
        };

        _linkServiceMock.GetLinksForUpdateAsync(Arg.Any<int>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns([link]);

        _githubClientMock
            .GetIssuesAsync("https://github.com/user/repo", Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([
                new GithubIssueResponse
                {
                    Title = "Old Issue",
                    User = new GithubUser { Login = "author" },
                    CreatedAt = DateTimeOffset.UtcNow.AddHours(-2),
                    Body = "Old issue",
                    HtmlUrl = "https://github.com/user/repo/issues/1",
                },
            ]);

        await _job.Execute(_contextMock);

        await _outboxRepositoryMock.DidNotReceive().AddAsync(Arg.Any<OutboxMessage>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenNewStackOverflowCommentFound_ShouldSendUpdate()
    {
        var fakeUrl = "https://stackoverflow.com/questions/12345/sample-question";
        var link = new LinkForUpdate
        {
            Id = 1,
            Url = fakeUrl,
            LastUpdatedAt = DateTimeOffset.UtcNow.AddHours(-2),
            Subscriptions = [new SubscriptionJsonDto { ChatId = 111 }],
        };

        _linkServiceMock.GetLinksForUpdateAsync(Arg.Any<int>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns([link]);

        var newComment = new StackOverflowComment
        {
            CommentId = 777,
            CreationDate = DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeSeconds(),
            BodyMarkdown = "Это новый тестовый комментарий к вопросу.",
            Owner = new StackOverflowOwner { DisplayName = "AwesomeUser" },
        };

        _stackOverflowClientMock.GetQuestionCommentsAsync(fakeUrl, Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>()).Returns([newComment]);

        _stackOverflowClientMock.GetAnswersAsync(fakeUrl, Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>()).Returns([]);

        await _job.Execute(_contextMock);

        await _outboxRepositoryMock
            .Received(1)
            .AddAsync(
                Arg.Is<OutboxMessage>(o =>
                    JsonSerializer.Deserialize<LinkUpdate>(o.Payload, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!.Url == fakeUrl
                    && o.Payload.Contains("111")
                    && JsonSerializer.Deserialize<LinkUpdate>(o.Payload, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!.Description.Contains("Это новый тестовый комментарий")
                    && JsonSerializer.Deserialize<LinkUpdate>(o.Payload, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!.Description.Contains("AwesomeUser")
                ),
                Arg.Any<CancellationToken>()
            );
    }
}
