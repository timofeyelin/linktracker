using System.Net;
using System.Text.Json;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;

namespace LinkTracker.Scrapper.Clients;

public class StackOverflowClient(HttpClient httpClient, ILogger<StackOverflowClient> logger) : IStackOverflowClient
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public async Task<StackOverflowResponse?> GetQuestionAsync(string url, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Начата обработка ссылки StackOverflow: {Url}", url);

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            logger.LogWarning("Передан невалидный формат URL: {Url}", url);
            return null;
        }

        var segments = uri.AbsolutePath.Trim('/').Split('/');
        if (segments.Length < 2 || !segments[0].Equals("questions", StringComparison.OrdinalIgnoreCase) || !long.TryParse(segments[1], out var questionId))
        {
            logger.LogWarning("Не удалось извлечь идентификатор вопроса из пути URL: {Path}", uri.AbsolutePath);
            return null;
        }

        var apiUrl = $"/2.3/questions/{questionId}?site=stackoverflow";
        logger.LogInformation("Запрос данных вопроса {QuestionId} через StackOverflow API: {ApiUrl}", questionId, apiUrl);

        var response = await httpClient.GetAsync(apiUrl, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            logger.LogInformation("Вопрос {QuestionId} не найден в системе StackOverflow", questionId);
            return null;
        }

        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<StackOverflowResponse>(JsonOptions, cancellationToken);

        if (result != null)
        {
            logger.LogInformation("Данные вопроса {QuestionId} успешно получены.", questionId);
        }

        return result;
    }

    public async Task<IReadOnlyList<StackOverflowAnswer>> GetAnswersAsync(string url, DateTimeOffset? since, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Запрос списка ответов для вопроса: {Url}", url);

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            logger.LogWarning("Передан невалидный формат URL: {Url}", url);
            return [];
        }

        var segments = uri.AbsolutePath.Trim('/').Split('/');
        if (segments.Length < 2 || !segments[0].Equals("questions", StringComparison.OrdinalIgnoreCase) || !long.TryParse(segments[1], out var questionId))
        {
            logger.LogWarning("Не удалось извлечь идентификатор вопроса из пути URL: {Path}", uri.AbsolutePath);
            return [];
        }

        var fromdate = since?.ToUnixTimeSeconds() ?? DateTimeOffset.UtcNow.AddDays(-1).ToUnixTimeSeconds();
        var apiUrl = $"/2.3/questions/{questionId}/answers?site=stackoverflow&fromdate={fromdate}&filter=withbody";
        logger.LogDebug("Запрос ответов через StackOverflow API: {ApiUrl}", apiUrl);

        var response = await httpClient.GetAsync(apiUrl, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            logger.LogInformation("Вопрос {QuestionId} не найден", questionId);
            return [];
        }

        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<StackOverflowAnswersResponse>(JsonOptions, cancellationToken);

        var answers = result?.Items ?? [];
        logger.LogInformation("Получено {Count} новых ответов для вопроса {QuestionId}", answers.Count, questionId);

        return answers;
    }

    public async Task<IReadOnlyList<StackOverflowComment>> GetQuestionCommentsAsync(string url, DateTimeOffset? since, CancellationToken cancellationToken = default)
    {
        if (!TryExtractQuestionId(url, out var questionId))
        {
            logger.LogWarning("Не удалось извлечь QuestionId из URL: {Url}", url);
            return [];
        }

        var fromdate = since?.ToUnixTimeSeconds() ?? DateTimeOffset.UtcNow.AddDays(-1).ToUnixTimeSeconds();

        logger.LogDebug("Запрос комментариев к вопросу {QuestionId} на StackOverflow. FromDate: {FromDate}", questionId, DateTimeOffset.FromUnixTimeSeconds(fromdate));

        var apiUrl = $"/2.3/questions/{questionId}/comments?site=stackoverflow&fromdate={fromdate}&filter=withbody";

        var response = await httpClient.GetAsync(apiUrl, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            logger.LogInformation("Комментарии для вопроса {QuestionId} не найдены (404)", questionId);
            return [];
        }

        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<StackOverflowCommentsResponse>(JsonOptions, cancellationToken);

        logger.LogDebug("Получено {Count} комментариев для вопроса {QuestionId}", result?.Items?.Count ?? 0, questionId);

        return result?.Items ?? [];
    }

    public async Task<IReadOnlyList<StackOverflowComment>> GetAnswersCommentsAsync(IEnumerable<long> answerIds, DateTimeOffset? since, CancellationToken cancellationToken = default)
    {
        var idsString = string.Join(";", answerIds);
        if (string.IsNullOrEmpty(idsString))
        {
            return [];
        }

        var fromdate = since?.ToUnixTimeSeconds() ?? DateTimeOffset.UtcNow.AddDays(-1).ToUnixTimeSeconds();

        logger.LogDebug("Запрос комментариев для ответов [{Ids}] на StackOverflow. FromDate: {FromDate}", idsString, DateTimeOffset.FromUnixTimeSeconds(fromdate));

        var apiUrl = $"/2.3/answers/{idsString}/comments?site=stackoverflow&fromdate={fromdate}&filter=withbody";

        var response = await httpClient.GetAsync(apiUrl, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            logger.LogInformation("Комментарии для ответов [{Ids}] не найдены (404)", idsString);
            return [];
        }

        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<StackOverflowCommentsResponse>(JsonOptions, cancellationToken);

        logger.LogDebug("Получено {Count} комментариев для ответов [{Ids}]", result?.Items?.Count ?? 0, idsString);

        return result?.Items ?? [];
    }

    private bool TryExtractQuestionId(string url, out long questionId)
    {
        questionId = 0;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var segments = uri.AbsolutePath.Trim('/').Split('/');
        return segments.Length >= 2 && segments[0].Equals("questions", StringComparison.OrdinalIgnoreCase) && long.TryParse(segments[1], out questionId);
    }
}
