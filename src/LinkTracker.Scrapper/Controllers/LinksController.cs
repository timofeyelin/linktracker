using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace LinkTracker.Scrapper.Controllers;

[ApiController]
[Route("links")]
public class LinksController(ILinkService linkService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ListLinksResponse>> GetLinks(
        [FromHeader(Name = "Tg-Chat-Id")] long tgChatId,
        [FromQuery] int limit = 100,
        [FromQuery] int offset = 0,
        CancellationToken ct = default)
    {
        var links = await linkService.GetLinksAsync(tgChatId, limit, offset, ct);

        var response = new ListLinksResponse { Links = links.Select(l => new LinkResponse { Id = l.Id, Url = l.Url, Tags = l.Tags, Filters = l.Filters }).ToList(), Size = links.Count };

        return Ok(response);
    }

    [HttpPost]
    public async Task<ActionResult<LinkResponse>> AddLink(
        [FromHeader(Name = "Tg-Chat-Id")] long tgChatId,
        [FromBody] AddLinkRequest request,
        CancellationToken ct)
    {
        var addedLink = await linkService.AddLinkAsync(tgChatId, request.Link, request.Tags, request.Filters, ct);

        var response = new LinkResponse { Id = addedLink!.Id, Url = addedLink.Url, Tags = addedLink.Tags, Filters = addedLink.Filters };

        return Ok(response);
    }

    [HttpDelete]
    public async Task<ActionResult<LinkResponse>> RemoveLink(
        [FromHeader(Name = "Tg-Chat-Id")] long tgChatId,
        [FromBody] RemoveLinkRequest request,
        CancellationToken ct)
    {
        var removedLink = await linkService.RemoveLinkAsync(tgChatId, request.Link, ct);

        var response = new LinkResponse { Id = removedLink!.Id, Url = removedLink.Url, Tags = removedLink.Tags, Filters = removedLink.Filters };

        return Ok(response);
    }
}