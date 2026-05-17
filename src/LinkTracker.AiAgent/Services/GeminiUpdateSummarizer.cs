using Google.GenAI;
using LinkTracker.AiAgent.Abstractions;
using LinkTracker.AiAgent.Options;
using Microsoft.Extensions.Options;

namespace LinkTracker.AiAgent.Services;

public sealed class GeminiUpdateSummarizer : IUpdateSummarizer
{
    private const string ApiKeyEnvironmentVariable = "GEMINI_API_KEY";

    private readonly Client _client;
    private readonly ILogger<GeminiUpdateSummarizer> _logger;
    private readonly string _model;

    public GeminiUpdateSummarizer(IOptions<AiAgentOptions> options, ILogger<GeminiUpdateSummarizer> logger)
    {
        var summarizationOptions = options.Value.Summarization;
        var apiKey = GetApiKey(summarizationOptions);

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Не найден ключ Gemini API. Укажите GEMINI_API_KEY в переменных окружения или AiAgent:Summarization:ApiKey в user-secrets.");
        }

        _model = summarizationOptions.Model;
        _logger = logger;
        _client = new Client(apiKey: apiKey);
    }

    public async Task<string> SummarizeAsync(string text, CancellationToken cancellationToken)
    {
        var prompt = CreatePrompt(text);

        _logger.LogInformation("Отправка текста на суммаризацию в Gemini. Модель: {Model}, длина текста: {Length}.", _model, text.Length);

        var response = await _client.Models.GenerateContentAsync(model: _model, contents: prompt).WaitAsync(cancellationToken);
        var summary = response.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text?.Trim();

        if (string.IsNullOrWhiteSpace(summary))
        {
            throw new InvalidOperationException("Gemini API вернул пустую суммаризацию.");
        }

        return summary;
    }

    private static string? GetApiKey(SummarizationOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.ApiKey))
        {
            return options.ApiKey;
        }

        return Environment.GetEnvironmentVariable(ApiKeyEnvironmentVariable);
    }

    private static string CreatePrompt(string text)
    {
        return $"""
                Сократи текст в 2-3 раза.
                Сохрани основной смысл обновления.
                Не добавляй ничего от себя.
                Ответь только сокращенным текстом.

                Текст:
                {text}
                """;
    }
}
