using System.Text;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class ListCommand(IScrapperClient scrapperClient, ILogger<ListCommand> logger) : IBotCommand
{
    public string Command => "/list";
    public string Description => "Показать отслеживаемые ссылки";
    public UserState[] HandledStates => Array.Empty<UserState>();

    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var chatId = message.Chat.Id;

        try
        {
            var response = await scrapperClient.GetLinksAsync(chatId, cancellationToken);
            var allLinks = response.Links;

            if (allLinks.Count == 0)
            {
                await botClient.SendMessage(chatId, ReplyMessages.ListEmpty, cancellationToken: cancellationToken);
                return;
            }

            var parts = message.Text?.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var targetTag = parts?.Length > 1 ? parts[1] : null;

            if (!string.IsNullOrEmpty(targetTag))
            {
                allLinks = allLinks.Where(l => l.Tags.Contains(targetTag, StringComparer.OrdinalIgnoreCase)).ToList();

                if (allLinks.Count == 0)
                {
                    var text = string.Format(ReplyMessages.ListEmptyForTagTemplate, targetTag);
                    await botClient.SendMessage(chatId, text, cancellationToken: cancellationToken);
                    return;
                }
            }

            var sb = new StringBuilder();
            var headerText = targetTag == null
                ? ReplyMessages.ListAllLinksHeader
                : string.Format(ReplyMessages.ListTagLinksHeaderTemplate, targetTag);

            sb.AppendLine(headerText);
            for (var i = 0; i < allLinks.Count; i++)
            {
                var link = allLinks[i];
                sb.AppendLine($"Ссылка {i + 1}: {link.Url}");
            }

            await botClient.SendMessage(chatId, sb.ToString(), cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при получении списка ссылок для {ChatId}", chatId);
            await botClient.SendMessage(chatId, ReplyMessages.ListError, cancellationToken: cancellationToken);
        }
    }
}