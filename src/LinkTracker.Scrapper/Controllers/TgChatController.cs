using LinkTracker.Scrapper.Core.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace LinkTracker.Scrapper.Controllers;

[ApiController]
[Route("tg-chat")]
public class TgChatController(ITgChatService chatService) : ControllerBase
{
    [HttpPost("{id}")]
    public async Task<IActionResult> RegisterChat(long id, CancellationToken ct)
    {
        await chatService.RegisterChatAsync(id, ct);

        return Ok("Чат зарегистрирован");
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteChat(long id, CancellationToken ct)
    {
        await chatService.DeleteChatAsync(id, ct);

        return Ok("Чат успешно удалён");
    }
}