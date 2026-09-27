namespace TBS.Web.Contracts.Search;

/// <summary>One book on the results grid.</summary>
/// <param name="Id">CoreProduct id. Also the stable trailing segment of the product URL.</param>
/// <param name="Slug">
/// URL slug for /book/{slug}-{id}. Supplied by the server so the frontend never
/// invents a URL that could diverge from the canonical one.
/// </param>
/// <param name="Title">Book title.</param>
/// <param name="Author">Primary author, empty when unknown.</param>
/// <param name="ImageUrl">
/// Extensionless cover URL, /covers/{id}. Always populated for a valid product: whether a
/// cover was actually acquired is resolved by nginx against the filesystem, which falls back
/// to a placeholder when nothing is stored. The frontend should not treat this as a signal
/// that a real cover exists.
/// </param>
/// <param name="FromPrice">
/// Cheapest known offer, labelled "from" in the UI. Sourced from the
/// Elasticsearch MinPrice metadata rather than from live offers: it is a
/// sort/filter key that may lag slightly, which is acceptable on a grid and is
/// what keeps results pages cheap and cacheable. The product page shows live
/// offers instead. Null when the book has no priced offers.
/// </param>
/// <param name="PriceDropped">
/// True when the last indexed change was a decrease, driving a "price drop"
/// badge. Relative to the previous indexed value, not a fixed time window.
/// </param>
/// <param name="OfferCount">Number of merchants with a current offer.</param>
public sealed record SearchResultItem(
    int Id,
    string Slug,
    string Title,
    string Author,
    string? ImageUrl,
    PriceDto? FromPrice,
    bool PriceDropped,
    int OfferCount);

/// <summary>One selectable value within a facet, with its result count.</summary>
/// <param name="Value">Raw value used in the query string.</param>
/// <param name="Label">Display label.</param>
/// <param name="Count">
/// Matching documents. Comes from an Elasticsearch aggregation over the whole
/// result set, which is precisely why facets cannot be computed client-side
/// from one page of results.
/// </param>
/// <param name="Selected">Whether this value is active in the current request.</param>
public sealed record FacetValue(
    string Value,
    string Label,
    long Count,
    bool Selected);

/// <summary>A group of facet values, e.g. Category or Author.</summary>
/// <param name="Key">Query string parameter this facet maps to.</param>
/// <param name="Label">Display heading.</param>
/// <param name="Indexable">
/// Whether selecting a value produces an indexable landing page. Only category
/// and author are indexable; everything else must render noindex,follow with a
/// canonical to the unfiltered page. Sent to the client so the decision lives
/// in one place on the server rather than being reimplemented in the frontend.
/// </param>
/// <param name="Values">Available values, ordered by count descending.</param>
public sealed record FacetGroup(
    string Key,
    string Label,
    bool Indexable,
    IReadOnlyList<FacetValue> Values);

/// <summary>Pagination state for numbered, indexable page links.</summary>
/// <param name="Page">Current 1-based page.</param>
/// <param name="PageSize">Results per page.</param>
/// <param name="TotalResults">
/// Total matches. May be a lower bound on very large result sets, since
/// Elasticsearch caps exact counting by default.
/// </param>
/// <param name="TotalPages">Total pages, already clamped to the supported depth.</param>
public sealed record PageInfo(
    int Page,
    int PageSize,
    long TotalResults,
    int TotalPages);

/// <summary>A rendered search results page.</summary>
/// <param name="Items">Results for this page.</param>
/// <param name="Facets">Facet groups with counts across the full result set.</param>
/// <param name="Page">Pagination state.</param>
/// <param name="Sort">Sort actually applied, echoed so the UI reflects clamping.</param>
/// <param name="Indexable">
/// Whether this exact result page should be indexed. False for non-indexable
/// facet combinations, deep pages and empty result sets. Computed server-side
/// so the crawl-budget policy cannot drift between backend and frontend.
/// </param>
/// <param name="CanonicalPath">
/// Path the page should declare as canonical, typically the same URL stripped
/// of non-indexable filters.
/// </param>
public sealed record SearchResponse(
    IReadOnlyList<SearchResultItem> Items,
    IReadOnlyList<FacetGroup> Facets,
    PageInfo Page,
    SearchSort Sort,
    bool Indexable,
    string CanonicalPath);
