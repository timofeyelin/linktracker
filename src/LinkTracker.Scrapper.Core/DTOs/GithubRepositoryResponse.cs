using System.Text.Json.Serialization;

namespace LinkTracker.Scrapper.Core.DTOs;

public record GithubRepositoryResponse
{
    [JsonPropertyName("id")] public long Id { get; init; }

    [JsonPropertyName("name")] public required string Name { get; init; }

    [JsonPropertyName("full_name")] public required string FullName { get; init; }

    [JsonPropertyName("updated_at")] public DateTimeOffset UpdatedAt { get; init; }

    [JsonPropertyName("pushed_at")] public DateTimeOffset PushedAt { get; init; }
}