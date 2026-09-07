namespace TBS.Web.Contracts.Search;

/// <summary>
/// A search request. Every field maps to a query string parameter, because
/// every filter, sort and page change must be a distinct, server-rendered,
/// linkable URL rather than client-side state.
/// </summary>
public sealed record SearchRequest
{
    /// <summary>Free-text query. Null or empty means browse rather than search.</summary>
    public string? Q { get; init; }

    /// <summary>
    /// Category filter. Indexable as an SEO landing page, so its values must
    /// stay stable — they become part of permanent URLs.
    /// </summary>
    public string? Category { get; init; }

    /// <summary>Author filter. Also indexable.</summary>
    public string? Author { get; init; }

    /// <summary>
    /// Publisher filter. Deliberately NOT indexable: it multiplies crawlable
    /// combinations without adding search demand.
    /// </summary>
    public string? Publisher { get; init; }

    /// <summary>
    /// Inclusive lower bound on the cheapest offer. Filtering on the minimum
    /// rather than on any offer matches what users mean by "under £10".
    /// </summary>
    public decimal? MinPrice { get; init; }

    public decimal? MaxPrice { get; init; }

    public SearchSort Sort { get; init; } = SearchSort.Relevance;

    /// <summary>1-based, matching the page numbers shown in the UI and in URLs.</summary>
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = DefaultPageSize;

    public const int DefaultPageSize = 24;

    /// <summary>
    /// Hard ceiling on page size. Without one, a crawler or scraper can request
    /// an unbounded page and turn a cheap query into an expensive one.
    /// </summary>
    public const int MaxPageSize = 96;

    /// <summary>
    /// Deepest page that will be served. Elasticsearch from+size degrades
    /// sharply beyond this, and genuine users never paginate that far — only
    /// crawlers do, which is also why pages past this point are noindex.
    /// </summary>
    public const int MaxPage = 100;

    /// <summary>
    /// Clamps user-supplied values into the supported range.
    ///
    /// Clamping rather than rejecting is deliberate: these values arrive from
    /// URLs that may be old, hand-edited or crawler-generated, and a 400 on a
    /// crawled URL wastes crawl budget and can drop the page from the index. A
    /// slightly adjusted result page is a better answer than an error.
    /// </summary>
    public SearchRequest Normalized() => this with
    {
        Page = Math.Clamp(Page < 1 ? 1 : Page, 1, MaxPage),
        PageSize = Math.Clamp(PageSize < 1 ? DefaultPageSize : PageSize, 1, MaxPageSize),
        Q = string.IsNullOrWhiteSpace(Q) ? null : Q.Trim(),
    };
}
