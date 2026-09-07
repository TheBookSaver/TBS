using TBS.DataAccess.Elastic;
using TBS.Web.Api.Services;
using TBS.Web.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace TBS.Web.Api.Controllers;

/// <summary>
/// Data for sitemap generation. The XML itself is rendered by the frontend,
/// which is the layer that knows the public URLs.
/// </summary>
[ApiController]
[Route("api/sitemap")]
public class SitemapController(
    IBookSearchRepository books,
    ILogger<SitemapController> logger) : ControllerBase
{
    /// <summary>
    /// Ids per sitemap page.
    ///
    /// Well under the 50,000 URL / 50MB limits per sitemap file. It is an id
    /// *range*, not a count: ids are sparse because deactivated products leave
    /// gaps, so a page yields at most this many URLs and usually fewer. Sizing
    /// conservatively keeps every page valid even if the catalogue becomes
    /// dense.
    /// </summary>
    public const int PageSize = 20_000;

    [HttpGet("index")]
    [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
    public async Task<ActionResult<SitemapIndexDto>> GetIndex(CancellationToken ct)
    {
        var (total, maxId) = await books.GetCatalogueBoundsAsync(ct);

        return Ok(new SitemapIndexDto(total, maxId, PageSize));
    }

    /// <summary>
    /// URLs for one sitemap page, addressed by id range.
    ///
    /// Ranges rather than offsets: Elasticsearch rejects from+size beyond
    /// index.max_result_window, so an offset-based sitemap silently stops at
    /// 10,000 books — which for a catalogue site means most of the inventory
    /// never gets submitted for indexing.
    /// </summary>
    [HttpGet("products")]
    [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
    public async Task<ActionResult<IReadOnlyList<SitemapEntryDto>>> GetProducts(
        [FromQuery] int page, CancellationToken ct)
    {
        if (page < 0) return BadRequest();

        var fromId = page * PageSize;
        var toId = fromId + PageSize;

        var docs = await books.ListByIdRangeAsync(fromId, toId, PageSize, ct);

        logger.LogDebug("Sitemap page {Page} ids [{From},{To}) -> {Count} urls",
            page, fromId, toId, docs.Count);

        var entries = docs.Select(d => new SitemapEntryDto(
            Id: d.Id,
            Slug: string.IsNullOrWhiteSpace(d.Slug)
                ? SlugGenerator.Create(d.Name)
                : d.Slug,
            // Price movement counts as a change worth re-crawling: it is what
            // the page is actually about, and it drives the price shown in
            // rich results.
            LastModified: d.PriceUpdatedAt ?? d.AddedAt));

        return Ok(entries.ToList());
    }
}
