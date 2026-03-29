using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.Domain;
using LinkTracker.Bot.DTOs;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class UntrackCommand(
    IScrapperClient scrapperClient,
    ILogger<UntrackCommand> logger,
    IUserStateManager stateManager) : IBotCommand
{
    public string Command => "/untrack";
    public string Description => "Прекратить отслеживание ссылки";


    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var text = message.Text ?? string.Empty;
        var chatId = message.Chat.Id;

        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length > 1)
        {
            var url = parts[1];
            await TryRemoveLinkAsync(botClient, chatId, url, cancellationToken);
            return;
        }

        logger.LogInformation("Пользователь {ChatId} инициировал /untrack, ожидаем ссылку", chatId);
        stateManager.SetState(chatId, UserState.WaitingForUntrackUrl);
        await botClient.SendMessage(chatId, ReplyMessages.UntrackEnterUrl, cancellationToken: cancellationToken);
    }

    private async Task TryRemoveLinkAsync(ITelegramBotClient botClient, long chatId, string url, CancellationToken cancellationToken)
    {
        try
        {
            var request = new RemoveLinkRequest { Link = url };
            await scrapperClient.RemoveLinkAsync(chatId, request, cancellationToken);

            logger.LogInformation("Пользователь {ChatId} удалил ссылку {Url}", chatId, url);
            await botClient.SendMessage(chatId, ReplyMessages.UntrackSuccess, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось удалить ссылку {Url} для пользователя {ChatId}", url, chatId);
            await botClient.SendMessage(chatId, ReplyMessages.UntrackNotFoundOrError, cancellationToken: cancellationToken);
        }
    }
}