using System.ComponentModel.DataAnnotations;
using LinkTracker.Scrapper.Core.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace LinkTracker.Scrapper.Controllers;

[ApiController]
[Route("tg-chat")]
public class TgChatController(ITgChatService chatService, ILinksCacheService linksCacheService, ILogger<TgChatController> logger) : ControllerBase
{
    [HttpPost("{chatId}")]
    public async Task<IActionResult> RegisterChat([Required] long chatId, CancellationToken ct)
    {
        logger.LogInformation("Начата регистрация нового чата {ChatId}", chatId);

        await chatService.RegisterChatAsync(chatId, ct);

        logger.LogInformation("Чат {ChatId} успешно зарегистрирован", chatId);

        return Ok();
    }

    [HttpDelete("{chatId}")]
    public async Task<IActionResult> DeleteChat([Required] long chatId, CancellationToken ct)
    {
        logger.LogInformation("Начато удаление чата {ChatId}", chatId);

        await chatService.DeleteChatAsync(chatId, ct);
        await linksCacheService.InvalidateAsync(chatId, ct);

        logger.LogInformation("Чат {ChatId} успешно удален и все связанные данные стерты", chatId);

        return Ok();
    }
}
