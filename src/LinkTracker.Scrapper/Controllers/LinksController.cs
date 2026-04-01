using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;
using Microsoft.AspNetCore.Mvc;

namespace LinkTracker.Scrapper.Controllers;

[ApiController]
[Route("links")]
public class LinksController(ILinkService linkService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ListLinksResponse>> GetLinks(
        [FromHeader(Name = "Tg-Chat-Id")] long chatId,
        [FromQuery] string[]? tags,
        [FromQuery] int limit = 100,
        [FromQuery] int offset = 0,
        CancellationToken ct = default)
    {
        var links = await linkService.GetLinksAsync(chatId, tags, limit, offset, ct);

        var response = new ListLinksResponse { Links = links.Select(l => new LinkResponse { Id = l.Id, Url = l.Url, Tags = l.Tags, Filters = l.Filters }).ToList(), Size = links.Count };

        return Ok(response);
    }

    [HttpPost]
    public async Task<ActionResult<LinkResponse>> AddLink(
        [FromHeader(Name = "Tg-Chat-Id")] long chatId,
        [FromBody] AddLinkRequest request,
        CancellationToken ct)
    {
        var addedLink = await linkService.AddLinkAsync(chatId, request.Link, request.Tags, request.Filters, ct);

        var response = new LinkResponse { Id = addedLink!.Id, Url = addedLink.Url, Tags = addedLink.Tags, Filters = addedLink.Filters };

        return Ok(response);
    }

    [HttpDelete]
    public async Task<ActionResult<LinkResponse>> RemoveLink(
        [FromHeader(Name = "Tg-Chat-Id")] long chatId,
        [FromBody] RemoveLinkRequest request,
        CancellationToken ct)
    {
        var removedLink = await linkService.RemoveLinkAsync(chatId, request.Link, ct);

        var response = new LinkResponse { Id = removedLink!.Id, Url = removedLink.Url, Tags = removedLink.Tags, Filters = removedLink.Filters };

        return Ok(response);
    }

    [HttpGet("check")]
    public async Task<ActionResult<bool>> CheckLinkExists(
        [FromHeader(Name = "Tg-Chat-Id")] long chatId,
        [FromQuery] string url,
        CancellationToken ct)
    {
        var exists = await linkService.CheckLinkExistsAsync(chatId, url, ct);

        return Ok(exists);
    }
}