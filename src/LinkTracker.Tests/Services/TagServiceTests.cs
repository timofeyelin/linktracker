using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Exceptions;
using LinkTracker.Scrapper.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace LinkTracker.Tests.Services;

public class TagServiceTests
{
    private readonly ITagRepository _tagRepositoryMock;
    private readonly TagService _tagService;

    public TagServiceTests()
    {
        _tagRepositoryMock = Substitute.For<ITagRepository>();
        var loggerMock = Substitute.For<ILogger<TagService>>();

        _tagService = new TagService(_tagRepositoryMock, loggerMock);
    }

    [Fact]
    public async Task GetAllTagsAsync_ShouldReturnTagsFromRepository()
    {
        var chatId = 12345L;
        var limit = 10;
        var offset = 0;
        var expectedTags = new List<string> { "tag1", "tag2", "tag3" };

        _tagRepositoryMock.GetAllByChatIdAsync(chatId, limit, offset, Arg.Any<CancellationToken>()).Returns(expectedTags);

        var result = await _tagService.GetAllTagsAsync(chatId, limit, offset, CancellationToken.None);

        Assert.Equal(expectedTags, result);

        await _tagRepositoryMock.Received(1).GetAllByChatIdAsync(chatId, limit, offset, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetAllTagsAsync_WhenNoTags_ShouldReturnEmptyList()
    {
        var chatId = 12345L;
        var limit = 10;
        var offset = 0;

        _tagRepositoryMock.GetAllByChatIdAsync(chatId, limit, offset, Arg.Any<CancellationToken>()).Returns(new List<string>());

        var result = await _tagService.GetAllTagsAsync(chatId, limit, offset, CancellationToken.None);

        Assert.Empty(result);

        await _tagRepositoryMock.Received(1).GetAllByChatIdAsync(chatId, limit, offset, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddTagAsync_ShouldCallRepositoryWithTrimmedName()
    {
        var chatId = 12345L;
        var tagName = "my-tag";

        await _tagService.AddTagAsync(chatId, tagName, CancellationToken.None);

        await _tagRepositoryMock.Received(1).AddAsync(chatId, "my-tag", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddTagAsync_WhenTagAlreadyExists_ShouldThrowTagAlreadyExistsException()
    {
        var chatId = 12345L;
        var tagName = "existing-tag";
        _tagRepositoryMock.AddAsync(chatId, tagName, Arg.Any<CancellationToken>()).ThrowsAsync(new TagAlreadyExistsException($"Тег '{tagName}' уже существует."));

        var exception = await Assert.ThrowsAsync<TagAlreadyExistsException>(() => _tagService.AddTagAsync(chatId, tagName, CancellationToken.None));

        Assert.Contains(tagName, exception.Message);
    }

    [Fact]
    public async Task RemoveTagAsync_ShouldCallRepositoryWithTrimmedName()
    {
        var chatId = 12345L;
        var tagName = "my-tag";

        await _tagService.RemoveTagAsync(chatId, tagName, CancellationToken.None);

        await _tagRepositoryMock.Received(1).RemoveAsync(chatId, "my-tag", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveTagAsync_WhenTagNotFound_ShouldThrowTagNotFoundException()
    {
        var chatId = 12345L;
        var tagName = "non-existing-tag";
        _tagRepositoryMock.RemoveAsync(chatId, tagName, Arg.Any<CancellationToken>()).ThrowsAsync(new TagNotFoundException($"Тег '{tagName}' не найден."));

        var exception = await Assert.ThrowsAsync<TagNotFoundException>(() => _tagService.RemoveTagAsync(chatId, tagName, CancellationToken.None));

        Assert.Contains(tagName, exception.Message);
    }

    [Fact]
    public async Task UpdateTagAsync_ShouldCallRepositoryWithTrimmedNames()
    {
        var chatId = 12345L;
        var oldName = "old-tag";
        var newName = "new-tag";

        await _tagService.UpdateTagAsync(chatId, oldName, newName, CancellationToken.None);

        await _tagRepositoryMock.Received(1).UpdateAsync(chatId, "old-tag", "new-tag", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateTagAsync_WhenTagNotFound_ShouldThrowTagNotFoundException()
    {
        var chatId = 12345L;
        var oldName = "non-existing";
        var newName = "new-name";
        _tagRepositoryMock.UpdateAsync(chatId, oldName, newName, Arg.Any<CancellationToken>()).ThrowsAsync(new TagNotFoundException($"Тег '{oldName}' не найден."));

        var exception = await Assert.ThrowsAsync<TagNotFoundException>(() => _tagService.UpdateTagAsync(chatId, oldName, newName, CancellationToken.None));

        Assert.Contains(oldName, exception.Message);
    }

    [Fact]
    public async Task UpdateTagAsync_WhenNewNameAlreadyExists_ShouldThrowTagAlreadyExistsException()
    {
        var chatId = 12345L;
        var oldName = "old-tag";
        var newName = "existing-tag";
        _tagRepositoryMock.UpdateAsync(chatId, oldName, newName, Arg.Any<CancellationToken>()).ThrowsAsync(new TagAlreadyExistsException($"Тег '{newName}' уже существует."));

        var exception = await Assert.ThrowsAsync<TagAlreadyExistsException>(() => _tagService.UpdateTagAsync(chatId, oldName, newName, CancellationToken.None));

        Assert.Contains(newName, exception.Message);
    }
}
