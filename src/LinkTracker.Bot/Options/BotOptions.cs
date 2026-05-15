namespace LinkTracker.Bot.Options;

public record BotOptions
{
    public string BotToken { get; init; } = string.Empty;
}
