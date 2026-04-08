using System.Net;
using System.Text.Json;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;

namespace LinkTracker.Scrapper.Clients;

public class GithubClient(HttpClient httpClient, ILogger<GithubClient> logger) : IGithubClient
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public async Task<GithubRepositoryResponse?> GetRepositoryAsync(string url, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Начата обработка ссылки GitHub: {Url}", url);

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            logger.LogWarning("Передан невалидный формат URL: {Url}", url);
            return null;
        }

        var segments = uri.AbsolutePath.Trim('/').Split('/');
        if (segments.Length < 2)
        {
            logger.LogWarning("В пути URL отсутствуют данные владельца и репозитория: {Path}", uri.AbsolutePath);
            return null;
        }

        var owner = segments[0];
        var repo = segments[1];

        var apiUrl = $"/repos/{owner}/{repo}";
        logger.LogInformation("Запрос данных репозитория {Owner}/{Repo} через GitHub API: {ApiUrl}", owner, repo, apiUrl);

        var response = await httpClient.GetAsync(apiUrl, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            logger.LogInformation("Репозиторий {Owner}/{Repo} не найден в системе GitHub", owner, repo);
            return null;
        }

        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<GithubRepositoryResponse>(JsonOptions, cancellationToken);

        if (result != null)
        {
            logger.LogInformation("Данные репозитория {Owner}/{Repo} успешно получены. Дата последнего обновления: {PushedAt}",
                owner, repo, result.PushedAt);
        }

        return result;
    }
}