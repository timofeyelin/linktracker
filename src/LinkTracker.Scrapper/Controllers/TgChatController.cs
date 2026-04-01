using LinkTracker.Scrapper.Core.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace LinkTracker.Scrapper.Controllers;

[ApiController]
[Route("tg-chat")]
public class TgChatController(ITgChatService chatService) : ControllerBase
{
    [HttpPost("{chatId}")]
    public async Task<IActionResult> RegisterChat(long chatId, CancellationToken ct)
    {
        await chatService.RegisterChatAsync(chatId, ct);

        return Ok();
    }

    [HttpDelete("{chatId}")]
    public async Task<IActionResult> DeleteChat(long chatId, CancellationToken ct)
    {
        await chatService.DeleteChatAsync(chatId, ct);

        return Ok();
    }
}