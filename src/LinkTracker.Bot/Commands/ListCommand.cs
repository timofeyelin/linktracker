using System.Text;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Types;
namespace LinkTracker.Bot.Commands;

public class ListCommand : IBotCommand
{
    private readonly ILinkRepository _linkRepository;
    private readonly ILogger<ListCommand> _logger;

    public ListCommand(ILinkRepository linkRepository, ILogger<ListCommand> logger)
    {
        _linkRepository = linkRepository;
        _logger = logger;
    }

    public string Command => "/list";
    public string Description => "Показать отслеживаемые ссылки";
    public UserState[] HandledStates => Array.Empty<UserState>();
    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var chatId = message.Chat.Id;

        var allLinks = await _linkRepository.GetByTelegramIdAsync(chatId, cancellationToken);

        if (allLinks == null || allLinks.Count == 0)
        {
            await botClient.SendMessage(
                chatId: chatId,
                text: "У вас пока нет отслеживаемых ссылок. Используйте /track, чтобы добавить первую!",
                cancellationToken: cancellationToken);
            return;
        }
        var parts = message.Text?.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var targetTag = parts?.Length > 1 ? parts[1] : null;

        if (!string.IsNullOrEmpty(targetTag))
        {
            allLinks = allLinks
                .Where(l => l.Tags.Contains(targetTag, StringComparer.OrdinalIgnoreCase))
                .ToList();

            if (allLinks.Count == 0)
            {
                await botClient.SendMessage(
                    chatId: chatId,
                    text: $"У вас нет ссылок с тегом '{targetTag}'.",
                    cancellationToken: cancellationToken);
                return;
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine(targetTag == null ? "Все ссылки:" : $"Ссылки с тегом '{targetTag}':");
        for (var i = 0; i < allLinks.Count; i++)
        {
            var link = allLinks[i];
            sb.AppendLine($"Ссылка {i + 1}: {link.Url}");

        }
        await botClient.SendMessage(
            chatId: chatId,
            text: sb.ToString(),
            cancellationToken: cancellationToken);
    }
}