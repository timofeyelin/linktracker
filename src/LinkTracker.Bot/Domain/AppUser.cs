namespace LinkTracker.Bot.Domain;

public class AppUser
{
    public long TelegramId { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Username { get; set; }
    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;
    
}