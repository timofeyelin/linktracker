using System.Text;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class ListCommand : IBotCommand
{
    private readonly ILogger<ListCommand> _logger;
    private readonly IScrapperClient _scrapperClient;

    public ListCommand(IScrapperClient scrapperClient, ILogger<ListCommand> logger)
    {
        _scrapperClient = scrapperClient;
        _logger = logger;
    }

    public string Command => "/list";
    public string Description => "Показать отслеживаемые ссылки";
    public UserState[] HandledStates => Array.Empty<UserState>();

    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var chatId = message.Chat.Id;

        try
        {
            var response = await _scrapperClient.GetLinksAsync(chatId, cancellationToken);
            var allLinks = response.Links;

            if (allLinks.Count == 0)
            {
                await botClient.SendMessage(chatId, "У вас пока нет отслеживаемых ссылок. Используйте /track, чтобы добавить первую!", cancellationToken: cancellationToken);
                return;
            }

            var parts = message.Text?.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var targetTag = parts?.Length > 1 ? parts[1] : null;

            if (!string.IsNullOrEmpty(targetTag))
            {
                allLinks = allLinks.Where(l => l.Tags.Contains(targetTag, StringComparer.OrdinalIgnoreCase)).ToList();

                if (allLinks.Count == 0)
                {
                    await botClient.SendMessage(chatId, $"У вас нет ссылок с тегом '{targetTag}'.", cancellationToken: cancellationToken);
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

            await botClient.SendMessage(chatId, sb.ToString(), cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при получении списка ссылок для {ChatId}", chatId);
            await botClient.SendMessage(chatId, "Произошла ошибка при получении списка ссылок. Возможно, вы еще не зарегистрированы (/start).", cancellationToken: cancellationToken);
        }
    }
}