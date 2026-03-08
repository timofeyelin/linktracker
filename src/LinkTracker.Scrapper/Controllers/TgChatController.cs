using LinkTracker.Scrapper.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace LinkTracker.Scrapper.Controllers;

[ApiController]
[Route("tg-chat")]
public class TgChatController : ControllerBase
{
    private readonly ITgChatService _chatService;

    public TgChatController(ITgChatService chatService)
    {
        _chatService = chatService;
    }

    [HttpPost("{id}")]
    public async Task<IActionResult> RegisterChat(long id, CancellationToken ct)
    {
        await _chatService.RegisterChatAsync(id, ct);

        return Ok("Чат зарегистрирован");
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteChat(long id, CancellationToken ct)
    {
        await _chatService.DeleteChatAsync(id, ct);

        return Ok("Чат успешно удалён");
    }
}