using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.DTO;

namespace LinkTracker.Bot.Clients;

public class ScrapperClient(HttpClient httpClient, ILogger<ScrapperClient> logger) : IScrapperClient
{
    public async Task RegisterChatAsync(long chatId, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Выполнение HTTP-запроса на регистрацию чата {ChatId}", chatId);
        var response = await httpClient.PostAsync($"/tg-chat/{chatId}", null, cancellationToken);
        response.EnsureSuccessStatusCode();
        logger.LogDebug("HTTP-запрос на регистрацию чата {ChatId} выполнен успешно", chatId);
    }

    public async Task DeleteChatAsync(long chatId, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Выполнение HTTP-запроса на удаление чата {ChatId}", chatId);
        var response = await httpClient.DeleteAsync($"/tg-chat/{chatId}", cancellationToken);
        response.EnsureSuccessStatusCode();
        logger.LogDebug("HTTP-запрос на удаление чата {ChatId} выполнен успешно", chatId);
    }

    public async Task<ListLinksResponse> GetLinksAsync(long chatId, string[]? tags = null, CancellationToken cancellationToken = default)
    {
        var url = "/links";
        logger.LogDebug("Выполнение HTTP-запроса списка ссылок для чата {ChatId}. Теги: {Tags}", chatId, tags ?? []);

        if (tags != null && tags.Length > 0)
        {
            var queryString = string.Join("&", tags.Select(t => $"tags={Uri.EscapeDataString(t)}"));
            url = $"{url}?{queryString}";
        }

        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("Tg-Chat-Id", chatId.ToString());

        var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<ListLinksResponse>(cancellationToken);

        if (result == null)
        {
            logger.LogError("Не удалось десериализовать ListLinksResponse для чата {ChatId}", chatId);
            throw new InvalidOperationException("Не удалось десериализовать ListLinksResponse");
        }

        logger.LogDebug("HTTP-запрос получения ссылок выполнен. Найдено: {Count}", result.Links.Count);
        return result;
    }

    public async Task<LinkResponse> AddLinkAsync(long chatId, AddLinkRequest requestBody, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Выполнение HTTP-запроса на добавление ссылки {Url} для чата {ChatId}", requestBody.Link, chatId);

        var request = new HttpRequestMessage(HttpMethod.Post, "/links");
        request.Headers.Add("Tg-Chat-Id", chatId.ToString());
        request.Content = JsonContent.Create(requestBody);

        var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<LinkResponse>(cancellationToken);

        if (result == null)
        {
            logger.LogError("Не удалось десериализовать LinkResponse при добавлении ссылки {Url} для чата {ChatId}", requestBody.Link, chatId);
            throw new InvalidOperationException("Не удалось десериализовать LinkResponse");
        }

        logger.LogDebug("HTTP-запрос на добавление ссылки {Url} выполнен успешно", result.Url);
        return result;
    }

    public async Task<LinkResponse> RemoveLinkAsync(long chatId, RemoveLinkRequest requestBody, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Выполнение HTTP-запроса на удаление ссылки {Url} для чата {ChatId}", requestBody.Link, chatId);

        var request = new HttpRequestMessage(HttpMethod.Delete, "/links");
        request.Headers.Add("Tg-Chat-Id", chatId.ToString());
        request.Content = JsonContent.Create(requestBody);

        var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<LinkResponse>(cancellationToken);

        if (result == null)
        {
            logger.LogError("Не удалось десериализовать LinkResponse при удалении ссылки {Url} для чата {ChatId}", requestBody.Link, chatId);
            throw new InvalidOperationException("Не удалось десериализовать LinkResponse");
        }

        logger.LogDebug("HTTP-запрос на удаление ссылки {Url} выполнен успешно", result.Url);
        return result;
    }

    public async Task<bool> CheckLinkExistsAsync(long chatId, string url, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Выполнение HTTP-запроса проверки наличия ссылки {Url} для чата {ChatId}", url, chatId);

        var encodedUrl = Uri.EscapeDataString(url);
        var requestUrl = $"/links/check?url={encodedUrl}";

        var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
        request.Headers.Add("Tg-Chat-Id", chatId.ToString());

        var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<bool>(cancellationToken);

        logger.LogDebug("HTTP-запрос проверки ссылки {Url} выполнен. Результат: {Exists}", url, result);
        return result;
    }
}
