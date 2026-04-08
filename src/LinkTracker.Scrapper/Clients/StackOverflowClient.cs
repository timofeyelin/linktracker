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
        if (segments.Length < 2 ||
            !segments[0].Equals("questions", StringComparison.OrdinalIgnoreCase) ||
            !long.TryParse(segments[1], out var questionId))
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
            logger.LogInformation("Данные вопроса {QuestionId} успешно получены.",
                questionId);
        }

        return result;
    }
}