using System.ComponentModel.DataAnnotations;
using System.Net;
using LinkTracker.Bot.DTO;
using LinkTracker.Bot.Services;
using Microsoft.AspNetCore.Mvc;

namespace LinkTracker.Bot.Controllers;

[ApiController]
[Route("updates")]
public class UpdatesController(NotificationQueue queue, ILogger<UpdatesController> logger) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> ProcessUpdate([FromBody] [Required] LinkUpdate updateRequest, CancellationToken cancellationToken)
    {
        logger.LogInformation("Получено обновление для ссылки {Url}. Количество целевых чатов для рассылки: {Count}",
            updateRequest.Url, updateRequest.ChatIds.Length);

        var safeUrl = WebUtility.HtmlEncode(updateRequest.Url);
        var safeDescription = WebUtility.HtmlEncode(updateRequest.Description);
        var messageText = $"<b>Обновление по отслеживаемой ссылке!</b>\n\n<a href=\"{safeUrl}\">{safeUrl}</a>\n\n<i>{safeDescription}</i>";

        foreach (var chatId in updateRequest.ChatIds)
        {
            logger.LogDebug("Постановка уведомления в очередь. Чат: {ChatId}, Ссылка: {Url}", chatId, updateRequest.Url);
            await queue.EnqueueAsync(new NotificationMessage(chatId, messageText), cancellationToken);
        }

        logger.LogInformation("Обработка обновления для ссылки {Url} завершена успешно. Все уведомления переданы в очередь", updateRequest.Url);
        return Ok("Обновление обработано");
    }
}