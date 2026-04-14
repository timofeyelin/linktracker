using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Options;
using LinkTracker.Scrapper.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Quartz;

namespace LinkTracker.Tests.Services;

public class LinkUpdaterJobTests
{
    private readonly IMessageSender _messageSenderMock;
    private readonly IJobExecutionContext _contextMock;
    private readonly IGithubClient _githubClientMock;
    private readonly LinkUpdaterJob _job;
    private readonly ILinkService _linkServiceMock;
    private readonly ILogger<LinkUpdaterJob> _loggerMock;
    private readonly IStackOverflowClient _stackOverflowClientMock;

    public LinkUpdaterJobTests()
    {
        _loggerMock = Substitute.For<ILogger<LinkUpdaterJob>>();
        _linkServiceMock = Substitute.For<ILinkService>();
        _githubClientMock = Substitute.For<IGithubClient>();
        _stackOverflowClientMock = Substitute.For<IStackOverflowClient>();
        _messageSenderMock = Substitute.For<IMessageSender>();
        _contextMock = Substitute.For<IJobExecutionContext>();

        _contextMock.CancellationToken.Returns(CancellationToken.None);

        _job = new LinkUpdaterJob(
            _loggerMock,
            _linkServiceMock,
            _githubClientMock,
            _stackOverflowClientMock,
            _messageSenderMock,
            Options.Create(new SchedulerOptions { BatchSize = 50, Interval = TimeSpan.FromSeconds(10) }));
    }

    [Fact]
    public async Task Execute_WhenUpdateFound_ShouldSendUpdateOnlyToTrackedUsers()
    {
        var trackedLink1 = new TrackedLink { Id = 1, ChatId = 111, Url = "https://github.com/user/repo1", LastUpdatedAt = DateTimeOffset.MinValue };
        var trackedLink2 = new TrackedLink { Id = 2, ChatId = 222, Url = "https://github.com/user/repo2", LastUpdatedAt = DateTimeOffset.UtcNow };

        _linkServiceMock.GetAllLinksAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var offset = callInfo.ArgAt<int>(1);
                return offset == 0 ? [trackedLink1, trackedLink2] : [];
            });

        _githubClientMock.GetRepositoryAsync("https://github.com/user/repo1", Arg.Any<CancellationToken>())
            .Returns(new GithubRepositoryResponse { Id = 1, Name = "repo1", FullName = "user/repo1", UpdatedAt = DateTimeOffset.UtcNow });

        _githubClientMock.GetRepositoryAsync("https://github.com/user/repo2", Arg.Any<CancellationToken>())
            .Returns(new GithubRepositoryResponse { Id = 2, Name = "repo2", FullName = "user/repo2", UpdatedAt = DateTimeOffset.MinValue });


        await _job.Execute(_contextMock);


        await _messageSenderMock.Received(1).SendAsync(
            Arg.Any<LinkUpdate>(),
            Arg.Any<CancellationToken>());

        await _messageSenderMock.Received().SendAsync(
            Arg.Is<LinkUpdate>(u => u.ChatIds.Contains(111) && !u.ChatIds.Contains(222)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenApiClientThrowsException_ShouldNotCrashAndContinueProcessing()
    {
        var badLink = new TrackedLink { Id = 1, ChatId = 111, Url = "https://github.com/bad/repo", LastUpdatedAt = DateTimeOffset.MinValue };
        var goodLink = new TrackedLink { Id = 2, ChatId = 222, Url = "https://github.com/good/repo", LastUpdatedAt = DateTimeOffset.MinValue };

        _linkServiceMock.GetAllLinksAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var offset = callInfo.ArgAt<int>(1);
                return offset == 0 ? [badLink, goodLink] : [];
            });

        _githubClientMock.GetRepositoryAsync("https://github.com/bad/repo", Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Response status code does not indicate success: 500 (Internal Server Error)."));

        _githubClientMock.GetRepositoryAsync("https://github.com/good/repo", Arg.Any<CancellationToken>())
            .Returns(new GithubRepositoryResponse { Id = 2, Name = "repo", FullName = "good/repo", UpdatedAt = DateTimeOffset.UtcNow });

        var exception = await Record.ExceptionAsync(() => _job.Execute(_contextMock));


        Assert.Null(exception);

        await _messageSenderMock.Received(1).SendAsync(
            Arg.Is<LinkUpdate>(u => u.ChatIds.Contains(222)),
            Arg.Any<CancellationToken>());
    }
}
