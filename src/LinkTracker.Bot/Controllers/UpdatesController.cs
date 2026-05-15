using System.ComponentModel.DataAnnotations;
using LinkTracker.Bot.DTO;
using LinkTracker.Bot.Services;
using Microsoft.AspNetCore.Mvc;

namespace LinkTracker.Bot.Controllers;

[ApiController]
[Route("updates")]
public class UpdatesController(NotificationQueue queue, ILogger<UpdatesController> logger) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> ProcessUpdate([FromBody][Required] LinkUpdate updateRequest, CancellationToken cancellationToken)
    {
        logger.LogInformation("Получено обновление для ссылки {Url}. Количество целевых чатов для рассылки: {Count}", updateRequest.Url, updateRequest.ChatIds.Length);

        var messageText = UpdateMessageFormatter.Format(updateRequest);

        foreach (var chatId in updateRequest.ChatIds)
        {
            logger.LogDebug("Постановка уведомления в очередь. Чат: {ChatId}, Ссылка: {Url}", chatId, updateRequest.Url);
            await queue.EnqueueAsync(new NotificationMessage(chatId, messageText), cancellationToken);
        }

        logger.LogInformation("Обработка обновления для ссылки {Url} завершена успешно. Все уведомления переданы в очередь", updateRequest.Url);
        return Ok("Обновление обработано");
    }
}
