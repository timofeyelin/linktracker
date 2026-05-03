using System.ComponentModel.DataAnnotations;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;
using Microsoft.AspNetCore.Mvc;

namespace LinkTracker.Scrapper.Controllers;

[ApiController]
[Route("links")]
public class LinksController(ILinkService linkService, ILinksCacheService linksCacheService, ILogger<LinksController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ListLinksResponse>> GetLinks([FromHeader(Name = "Tg-Chat-Id")][Required] long chatId, [FromQuery] string[]? tags, [FromQuery][Range(1, 100)] int limit = 100, [FromQuery][Range(0, int.MaxValue)] int offset = 0, CancellationToken ct = default)
    {
        logger.LogInformation("Запрос списка ссылок для чата {ChatId}. Теги: {Tags}, Limit: {Limit}, Offset: {Offset}", chatId, tags ?? [], limit, offset);

        var response = await linksCacheService.GetOrCreateAsync(
            chatId,
            tags,
            limit,
            offset,
            async () =>
            {
                var links = await linkService.GetLinksAsync(chatId, tags, limit, offset, ct);

                return new ListLinksResponse
                {
                    Links = links
                        .Select(link => new LinkResponse
                        {
                            Id = link.Id,
                            Url = link.Url,
                            Tags = link.Tags,
                            Filters = link.Filters,
                        })
                        .ToList(),
                    Size = links.Count,
                };
            },
            ct
        );

        logger.LogInformation("Для чата {ChatId} возвращено {Count} ссылок", chatId, response.Size);

        return Ok(response);
    }

    [HttpPost]
    public async Task<ActionResult<LinkResponse>> AddLink([FromHeader(Name = "Tg-Chat-Id")][Required] long chatId, [FromBody][Required] AddLinkRequest request, CancellationToken ct)
    {
        logger.LogInformation("Запрос на добавление ссылки {Url} для чата {ChatId}. Теги: {Tags}", request.Link, chatId, request.Tags);

        var addedLink = await linkService.AddLinkAsync(chatId, request.Link, request.Tags, request.Filters, ct);

        await linksCacheService.InvalidateAsync(chatId, ct);

        var response = new LinkResponse
        {
            Id = addedLink!.Id,
            Url = addedLink.Url,
            Tags = addedLink.Tags,
            Filters = addedLink.Filters,
        };

        logger.LogInformation("Ссылка {Url} успешно добавлена для чата {ChatId}. Присвоен ID: {LinkId}", addedLink.Url, chatId, addedLink.Id);

        return Ok(response);
    }

    [HttpDelete]
    public async Task<ActionResult<LinkResponse>> RemoveLink([FromHeader(Name = "Tg-Chat-Id")][Required] long chatId, [FromBody][Required] RemoveLinkRequest request, CancellationToken ct)
    {
        logger.LogInformation("Запрос на удаление ссылки {Url} из отслеживания для чата {ChatId}", request.Link, chatId);

        var removedLink = await linkService.RemoveLinkAsync(chatId, request.Link, ct);

        await linksCacheService.InvalidateAsync(chatId, ct);

        var response = new LinkResponse
        {
            Id = removedLink!.Id,
            Url = removedLink.Url,
            Tags = removedLink.Tags,
            Filters = removedLink.Filters,
        };

        logger.LogInformation("Ссылка {Url} успешно удалена для чата {ChatId}", removedLink.Url, chatId);

        return Ok(response);
    }

    [HttpGet("check")]
    public async Task<ActionResult<bool>> CheckLinkExists([FromHeader(Name = "Tg-Chat-Id")][Required] long chatId, [FromQuery][Required][Url] string url, CancellationToken ct)
    {
        logger.LogInformation("Проверка существования ссылки {Url} для чата {ChatId}", url, chatId);

        var exists = await linkService.CheckLinkExistsAsync(chatId, url, ct);

        logger.LogInformation("Результат проверки ссылки {Url} для чата {ChatId}: {Exists}", url, chatId, exists);

        return Ok(exists);
    }
}
