using System.ComponentModel.DataAnnotations;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;
using Microsoft.AspNetCore.Mvc;

namespace LinkTracker.Scrapper.Controllers;

[ApiController]
[Route("tg-chat/{chatId}/tags")]
public class TagController(ITagService tagService, ILinksCacheService linksCacheService, ILogger<TagController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<string>>> GetAllTags([Required] long chatId, [FromQuery] [Range(1, 100)] int limit = 10, [FromQuery] [Range(0, int.MaxValue)] int offset = 0, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Запрос списка тегов для чата {ChatId}. Параметры: Limit={Limit}, Offset={Offset}", chatId, limit, offset);

        var tags = await tagService.GetAllTagsAsync(chatId, limit, offset, cancellationToken);

        logger.LogInformation("Для чата {ChatId} успешно получено {Count} тегов", chatId, tags.Count);

        return Ok(tags);
    }

    [HttpPost]
    public async Task<IActionResult> AddTag([Required] long chatId, [FromBody] [Required] AddTagRequest request, CancellationToken cancellationToken)
    {
        logger.LogInformation("Запрос на добавление тега {TagName} для чата {ChatId}", request.Name, chatId);

        await tagService.AddTagAsync(chatId, request.Name, cancellationToken);
        await linksCacheService.InvalidateAsync(chatId, cancellationToken);

        logger.LogInformation("Тег {TagName} успешно создан для чата {ChatId}", request.Name, chatId);

        return CreatedAtAction(nameof(GetAllTags), new { chatId }, request.Name);
    }

    [HttpPut]
    public async Task<IActionResult> UpdateTag([Required] long chatId, [FromBody] [Required] UpdateTagRequest request, CancellationToken cancellationToken)
    {
        logger.LogInformation("Запрос на изменение тега {OldName} на {NewName} для чата {ChatId}", request.OldName, request.NewName, chatId);

        await tagService.UpdateTagAsync(chatId, request.OldName, request.NewName, cancellationToken);
        await linksCacheService.InvalidateAsync(chatId, cancellationToken);

        logger.LogInformation("Тег {OldName} успешно изменен на {NewName} для чата {ChatId}", request.OldName, request.NewName, chatId);

        return Ok();
    }

    [HttpDelete]
    public async Task<IActionResult> RemoveTag([Required] long chatId, [FromQuery] [Required] [StringLength(50, MinimumLength = 1)] string tagName, CancellationToken cancellationToken)
    {
        logger.LogInformation("Запрос на удаление тега {TagName} у чата {ChatId}", tagName, chatId);

        await tagService.RemoveTagAsync(chatId, tagName, cancellationToken);
        await linksCacheService.InvalidateAsync(chatId, cancellationToken);

        logger.LogInformation("Тег {TagName} успешно удален у чата {ChatId}", tagName, chatId);

        return NoContent();
    }
}
