using System.Net;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Constants;
using LinkTracker.Bot.Domain;
using LinkTracker.Bot.DTOs;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands.Handlers;

public class UntrackUrlHandler(
    IScrapperClient scrapperClient,
    ILogger<UntrackUrlHandler> logger,
    IUserStateManager stateManager) : IStateHandler
{
    public UserState HandledState => UserState.WaitingForUntrackUrl;

    public async Task HandleAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var chatId = message.Chat.Id;
        var url = message.Text?.Trim() ?? string.Empty;

        try
        {
            var request = new RemoveLinkRequest { Link = url };
            await scrapperClient.RemoveLinkAsync(chatId, request, cancellationToken);

            logger.LogInformation("Пользователь {ChatId} удалил ссылку {Url}", chatId, url);
            await botClient.SendMessage(chatId, ReplyMessages.UntrackSuccess, cancellationToken: cancellationToken);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound) 
        {
            logger.LogInformation("Пользователь {ChatId} попытался удалить несуществующую ссылку {Url}", chatId, url);
            await botClient.SendMessage(chatId, ReplyMessages.UntrackNotFound, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Критическая ошибка при удалении ссылки {Url} для {ChatId}", url, chatId);
            await botClient.SendMessage(chatId, ReplyMessages.UntrackServerError, cancellationToken: cancellationToken);
        }
        finally
        {
            stateManager.ClearState(chatId);
        }
    }
}