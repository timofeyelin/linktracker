using System.Text.Json.Serialization;

namespace LinkTracker.Scrapper.DTO;

public record GithubRepositoryResponse
{
    public long Id { get; init; }

    public required string Name { get; init; }

    public required string FullName { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }

    public DateTimeOffset PushedAt { get; init; }
}
