using TBS.DataAccess.Elastic;
using TBS.Web.Api.Services;
using TBS.Web.Contracts;
using TBS.Web.Contracts.Search;
using Microsoft.AspNetCore.Mvc;

namespace TBS.Web.Api.Controllers;

/// <summary>
/// Public search. Every parameter is a query string value so that each distinct
/// view has its own server-rendered, linkable, indexable URL.
/// </summary>
[ApiController]
[Route("api/search")]
public class SearchController(
    IBookSearchRepository search,
    ILogger<SearchController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<SearchResponse>> Get(
        [FromQuery] SearchRequest request, CancellationToken ct)
    {
        // Clamped rather than validated: these URLs are crawled, bookmarked and
        // hand-edited, and answering a slightly odd one with a 400 wastes crawl
        // budget and can drop the page from the index.
        var normalized = request.Normalized();

        var result = await search.SearchAsync(SearchMapper.ToQuery(normalized), ct);

        logger.LogDebug("Search q={Query} page={Page} hits={Total}",
            normalized.Q, normalized.Page, result.Total);

        // Conversion is not wired up yet, so only the merchant's authoritative
        // amount is returned. The Approx* fields stay null, which the contract
        // defines as "show nothing" rather than "show zero".
        var response = SearchMapper.ToResponse(normalized, result, doc =>
            doc.MinPrice is null
                ? null
                : new PriceDto(doc.MinPrice.Value, ResolveCurrency(doc.Currency)));

        return Ok(response);
    }

    /// <summary>Autocomplete for the search bar.</summary>
    [HttpGet("suggest")]
    public async Task<ActionResult<IReadOnlyList<SuggestionDto>>> Suggest(
        [FromQuery] string q, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(q) || q.Trim().Length < 2)
            return Ok(Array.Empty<SuggestionDto>());

        var docs = await search.SuggestAsync(q.Trim(), ct: ct);

        var suggestions = docs.Select(d => new SuggestionDto(
            Id: d.Id,
            Title: d.Name,
            Author: d.Authors.Count > 0 ? d.Authors[0] : string.Empty,
            Path: SlugGenerator.ProductPath(
                string.IsNullOrWhiteSpace(d.Slug) ? SlugGenerator.Create(d.Name) : d.Slug,
                d.Id)))
            .ToList();

        return Ok(suggestions);
    }

    /// <summary>
    /// Falls back to GBP when a document predates the currency field.
    ///
    /// A migration aid, not a design. The ingestion pipeline populates the
    /// field and the column now defaults to GBP, so this only covers documents
    /// indexed before Currency was added to BookDocument. It can be removed
    /// once the catalogue has been fully reindexed.
    /// </summary>
    private static string ResolveCurrency(string currency) =>
        string.IsNullOrWhiteSpace(currency) ? "GBP" : currency;
}

/// <summary>One autocomplete suggestion.</summary>
public sealed record SuggestionDto(int Id, string Title, string Author, string Path);
