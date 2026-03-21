namespace LinkTracker.Scrapper.Core.DTOs;

public record LinkUpdate
{
    public long Id { get; init; }
    public required string Url { get; init; }
    public required string Description { get; init; }
    public long[] TgChatIds { get; init; } = [];
}