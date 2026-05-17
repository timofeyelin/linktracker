using System.Net;
using System.Text.Json;
using System.Globalization;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;

namespace LinkTracker.Scrapper.Clients;

public class GithubClient(HttpClient httpClient, ILogger<GithubClient> logger) : IGithubClient
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    private static readonly DateTimeOffset MinimumValidSince = DateTimeOffset.UnixEpoch;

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

        await EnsureSuccessAsync(response, cancellationToken);

        var result = await response.Content.ReadFromJsonAsync<GithubRepositoryResponse>(JsonOptions, cancellationToken);

        if (result != null)
        {
            logger.LogInformation("Данные репозитория {Owner}/{Repo} успешно получены. Дата последнего обновления: {PushedAt}", owner, repo, result.PushedAt);
        }

        return result;
    }

    public async Task<IReadOnlyList<GithubIssueResponse>> GetIssuesAsync(string url, DateTimeOffset? since, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Запрос списка Issues/PR для репозитория: {Url}", url);

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            logger.LogWarning("Передан невалидный формат URL: {Url}", url);
            return [];
        }

        var segments = uri.AbsolutePath.Trim('/').Split('/');
        if (segments.Length < 2)
        {
            logger.LogWarning("В пути URL отсутствуют данные владельца и репозитория: {Path}", uri.AbsolutePath);
            return [];
        }

        var owner = segments[0];
        var repo = segments[1];

        var sinceParam = FormatSince(NormalizeSince(since));
        var apiUrl = $"/repos/{owner}/{repo}/issues?state=all&since={Uri.EscapeDataString(sinceParam)}";
        logger.LogDebug("Запрос Issues/PR через GitHub API: {ApiUrl}", apiUrl);

        var response = await httpClient.GetAsync(apiUrl, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            logger.LogInformation("Репозиторий {Owner}/{Repo} не найден", owner, repo);
            return [];
        }

        await EnsureSuccessAsync(response, cancellationToken);

        var issues = await response.Content.ReadFromJsonAsync<List<GithubIssueResponse>>(JsonOptions, cancellationToken) ?? [];

        logger.LogInformation("Получено {Count} событий (Issues + PR) для {Owner}/{Repo}", issues.Count, owner, repo);

        return issues;
    }

    private static DateTimeOffset NormalizeSince(DateTimeOffset? since)
    {
        if (since is { } value && value > MinimumValidSince)
        {
            return value;
        }

        return DateTimeOffset.UtcNow.AddDays(-1);
    }

    private static string FormatSince(DateTimeOffset since)
    {
        return since.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
    }

    private async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        logger.LogWarning("GitHub API вернул {StatusCode}. Тело ответа: {Body}", (int)response.StatusCode, body);
        response.EnsureSuccessStatusCode();
    }
}
