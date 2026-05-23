using Google.GenAI;
using LinkTracker.AiAgent.Abstractions;
using LinkTracker.AiAgent.Options;
using Microsoft.Extensions.Options;

namespace LinkTracker.AiAgent.Services;

public sealed class GeminiUpdateSummarizer : IUpdateSummarizer
{
    private const string ApiKeyEnvironmentVariable = "GEMINI_API_KEY";

    private readonly string? _apiKey;
    private readonly ILogger<GeminiUpdateSummarizer> _logger;
    private readonly string _model;

    public GeminiUpdateSummarizer(IOptions<AiAgentOptions> options, ILogger<GeminiUpdateSummarizer> logger)
    {
        var summarizationOptions = options.Value.Summarization;
        _apiKey = GetApiKey(summarizationOptions);

        _model = summarizationOptions.Model;
        _logger = logger;
    }

    public async Task<string> SummarizeAsync(string text, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            _logger.LogWarning("Ключ Gemini API не настроен. Суммаризация пропущена.");
            return text;
        }

        var prompt = CreatePrompt(text);

        _logger.LogInformation("Отправка текста на суммаризацию в Gemini. Модель: {Model}, длина текста: {Length}.", _model, text.Length);

        var client = new Client(apiKey: _apiKey);
        var response = await client.Models.GenerateContentAsync(model: _model, contents: prompt).WaitAsync(cancellationToken);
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
