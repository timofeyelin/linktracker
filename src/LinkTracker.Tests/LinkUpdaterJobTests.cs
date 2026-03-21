using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTOs;
using LinkTracker.Scrapper.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Quartz;

namespace LinkTracker.Tests;

public class LinkUpdaterJobTests
{
    private readonly IBotClient _botClientMock;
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
        _botClientMock = Substitute.For<IBotClient>();
        _contextMock = Substitute.For<IJobExecutionContext>();

        _contextMock.CancellationToken.Returns(CancellationToken.None);

        _job = new LinkUpdaterJob(_loggerMock, _linkServiceMock, _githubClientMock, _stackOverflowClientMock, _botClientMock);
    }

    [Fact]
    public async Task Execute_WhenUpdateFound_ShouldSendUpdateOnlyToTrackedUsers()
    {
        var trackedLink1 = new TrackedLink
        {
            Id = 1,
            TgChatId = 111,
            Url = "https://github.com/user/repo1",
            LastUpdatedAt = DateTimeOffset.MinValue,
        };

        var trackedLink2 = new TrackedLink
        {
            Id = 2,
            TgChatId = 222,
            Url = "https://github.com/user/repo2",
            LastUpdatedAt = DateTimeOffset.UtcNow,
        };

        _linkServiceMock.GetAllLinksAsync(Arg.Any<int>(), Arg.Is<int>(0), Arg.Any<CancellationToken>()).Returns(new List<TrackedLink> { trackedLink1, trackedLink2 });

        _linkServiceMock.GetAllLinksAsync(Arg.Any<int>(), Arg.Is<int>(x => x > 0), Arg.Any<CancellationToken>()).Returns(new List<TrackedLink>());

        _githubClientMock
            .GetRepositoryAsync("user", "repo1", Arg.Any<CancellationToken>())
            .Returns(
                new GithubRepositoryResponse
                {
                    Id = 1,
                    Name = "repo1",
                    FullName = "user/repo1",
                    UpdatedAt = DateTimeOffset.UtcNow,
                }
            );

        _githubClientMock
            .GetRepositoryAsync("user", "repo2", Arg.Any<CancellationToken>())
            .Returns(
                new GithubRepositoryResponse
                {
                    Id = 2,
                    Name = "repo2",
                    FullName = "user/repo2",
                    UpdatedAt = DateTimeOffset.MinValue,
                }
            );

        await _job.Execute(_contextMock);

        await _botClientMock.Received(1).SendUpdateAsync(Arg.Any<LinkUpdate>(), Arg.Any<CancellationToken>());

        await _botClientMock.Received().SendUpdateAsync(Arg.Is<LinkUpdate>(u => u.TgChatIds.Contains(111) && !u.TgChatIds.Contains(222)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenApiClientThrowsException_ShouldNotCrashAndContinueProcessing()
    {
        var badLink = new TrackedLink
        {
            Id = 1,
            TgChatId = 111,
            Url = "https://github.com/bad/repo",
            LastUpdatedAt = DateTimeOffset.MinValue,
        };
        var goodLink = new TrackedLink
        {
            Id = 2,
            TgChatId = 222,
            Url = "https://github.com/good/repo",
            LastUpdatedAt = DateTimeOffset.MinValue,
        };

        _linkServiceMock.GetAllLinksAsync(Arg.Any<int>(), Arg.Is<int>(0), Arg.Any<CancellationToken>()).Returns(new List<TrackedLink> { badLink, goodLink });

        _linkServiceMock.GetAllLinksAsync(Arg.Any<int>(), Arg.Is<int>(x => x > 0), Arg.Any<CancellationToken>()).Returns(new List<TrackedLink>());

        _githubClientMock.GetRepositoryAsync("bad", "repo", Arg.Any<CancellationToken>()).Throws(new HttpRequestException("Response status code does not indicate success: 500 (Internal Server Error)."));

        _githubClientMock
            .GetRepositoryAsync("good", "repo", Arg.Any<CancellationToken>())
            .Returns(
                new GithubRepositoryResponse
                {
                    Id = 2,
                    Name = "repo",
                    FullName = "good/repo",
                    UpdatedAt = DateTimeOffset.UtcNow,
                }
            );

        var exception = await Record.ExceptionAsync(() => _job.Execute(_contextMock));

        Assert.Null(exception);

        await _botClientMock.Received(1).SendUpdateAsync(Arg.Is<LinkUpdate>(u => u.TgChatIds.Contains(222)), Arg.Any<CancellationToken>());
    }
}
