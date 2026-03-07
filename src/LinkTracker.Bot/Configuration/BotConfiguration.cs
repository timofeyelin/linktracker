namespace LinkTracker.Bot.Configuration;

public record BotConfiguration
{
    public string BotToken { get; init; } = string.Empty;
}