using LinkTracker.Bot.DTOs;
using Microsoft.AspNetCore.Mvc;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace LinkTracker.Bot.Controllers;

[ApiController]
[Route("updates")]
public class UpdatesController : ControllerBase
{
    private readonly ITelegramBotClient _botClient;
    private readonly ILogger<UpdatesController> _logger;

    public UpdatesController(ITelegramBotClient botClient, ILogger<UpdatesController> logger)
    {
        _botClient = botClient;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> ProcessUpdate([FromBody] LinkUpdate? updateRequest, CancellationToken cancellationToken)
    {
        if (updateRequest is null)
        {
            return BadRequest(new ApiErrorResponse
            {
                Description = "Некорректные параметры запроса",
                Code = "400",
                ExceptionName = "ArgumentNullException",
                ExceptionMessage = "Тело запроса не может быть пустым",
                Stacktrace = []
            });
        }

        _logger.LogInformation("Получено обновление для ссылки {Url}. Отправляем уведомления {Count} пользователям...",
            updateRequest.Url, updateRequest.TgChatIds.Length);


        foreach (var chatId in updateRequest.TgChatIds)
        {
            try
            {
                await _botClient.SendMessage(
                    chatId,
                    $"<b>Обновление по отслеживаемой ссылке!</b>\n\n<a href=\"{updateRequest.Url}\">{updateRequest.Url}</a>\n\n<i>{updateRequest.Description}</i>",
                    ParseMode.Html,
                    cancellationToken: cancellationToken
                );
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось отправить уведомление в чат {ChatId}", chatId);
            }
        }

        return Ok("Обновление обработано");
    }
}