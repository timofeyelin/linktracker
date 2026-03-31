using System.Net;
using LinkTracker.Bot.DTOs;
using LinkTracker.Bot.Services;
using Microsoft.AspNetCore.Mvc;

namespace LinkTracker.Bot.Controllers;

[ApiController]
[Route("updates")]
public class UpdatesController(NotificationQueue queue, ILogger<UpdatesController> logger) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> ProcessUpdate([FromBody] LinkUpdate updateRequest, CancellationToken cancellationToken)
    {
        logger.LogInformation("Получено обновление для ссылки {Url}. Отправляем уведомления {Count} пользователям...",
            updateRequest.Url, updateRequest.TgChatIds.Length);

        var safeUrl = WebUtility.HtmlEncode(updateRequest.Url);
        var safeDescription = WebUtility.HtmlEncode(updateRequest.Description);
        var messageText = $"<b>Обновление по отслеживаемой ссылке!</b>\n\n<a href=\"{safeUrl}\">{safeUrl}</a>\n\n<i>{safeDescription}</i>";

        foreach (var chatId in updateRequest.TgChatIds)
        {
            await queue.EnqueueAsync(new NotificationMessage(chatId, messageText), cancellationToken);
        }

        return Ok("Обновление обработано");
    }
}