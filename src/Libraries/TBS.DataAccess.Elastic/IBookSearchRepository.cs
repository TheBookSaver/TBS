namespace TBS.DataAccess.Elastic;

/// <summary>Sort orders supported by the book search.</summary>
public enum BookSearchSort
{
    Relevance = 0,
    PriceAsc = 1,
    PriceDesc = 2,
    Newest = 3,
    BiggestDrop = 4,
}

/// <summary>A facet bucket: one value and how many documents carry it.</summary>
public sealed record BookFacetBucket(string Value, long Count);

/// <summary>Facet counts for one field, across the entire result set.</summary>
public sealed record BookFacet(string Key, IReadOnlyList<BookFacetBucket> Buckets);

/// <summary>
/// A search request expressed in the index's own terms.
///
/// Deliberately independent of the web layer's DTOs: this library is shared
/// with the ingestion services, and coupling it to the website's contracts
/// would drag presentation concerns into the indexing path.
/// </summary>
public sealed record BookSearchQuery
{
    /// <summary>Free-text query. Null means match everything (browse).</summary>
    public string? Text { get; init; }

    public string? Category { get; init; }
    public string? Author { get; init; }
    public string? Publisher { get; init; }
    public string? Format { get; init; }
    public string? Language { get; init; }

    /// <summary>Bounds applied to the cheapest offer, matching what "under Â£10" means to a user.</summary>
    public decimal? MinPrice { get; init; }
    public decimal? MaxPrice { get; init; }

    public BookSearchSort Sort { get; init; } = BookSearchSort.Relevance;

    /// <summary>Zero-based offset. Callers translate 1-based page numbers.</summary>
    public int From { get; init; }

    public int Size { get; init; } = 24;

    /// <summary>
    /// Whether to compute facet aggregations. Skippable because aggregations
    /// cost meaningfully more than the hits themselves, and callers such as
    /// autocomplete or sitemap generation never display them.
    /// </summary>
    public bool IncludeFacets { get; init; } = true;
}

/// <summary>Outcome of a search.</summary>
/// <param name="Hits">Documents for the requested window.</param>
/// <param name="Total">
/// Total matches. Elasticsearch stops counting exactly past a threshold, so on
/// very large result sets this is a lower bound rather than an exact figure.
/// </param>
/// <param name="Facets">Facet counts over the whole result set, empty when not requested.</param>
public sealed record BookSearchResult(
    IReadOnlyList<BookDocument> Hits,
    long Total,
    IReadOnlyList<BookFacet> Facets);

/// <summary>
/// Read-side access to the "books" index.
///
/// Separate from <see cref="IBookIndexRepository"/> on purpose: that interface
/// exists to keep the index in sync and is driven by background services, while
/// this one serves user requests. They have different callers, different
/// latency expectations and different reasons to change.
/// </summary>
public interface IBookSearchRepository
{
    Task<BookSearchResult> SearchAsync(BookSearchQuery query, CancellationToken ct = default);

    /// <summary>Fetches a single book by CoreProduct id, or null if absent.</summary>
    Task<BookDocument?> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Title and author suggestions for the search bar. Returns whole documents
    /// so the caller can render a link without a second lookup.
    /// </summary>
    Task<IReadOnlyList<BookDocument>> SuggestAsync(
        string prefix, int size = 8, CancellationToken ct = default);

    /// <summary>
    /// Documents whose id falls in [fromId, toId), ordered by id.
    ///
    /// Sitemap generation walks the whole catalogue, which rules out from+size:
    /// Elasticsearch refuses offsets past index.max_result_window (10,000 by
    /// default), and even below that deep offsets get progressively more
    /// expensive. Slicing by id range instead keeps every page a cheap,
    /// bounded range scan on the primary key, and â€” unlike a cursor â€” makes
    /// each sitemap page URL stable and independently regenerable, which is
    /// what a sitemap index needs.
    /// </summary>
    Task<IReadOnlyList<BookDocument>> ListByIdRangeAsync(
        int fromId, int toId, int size, CancellationToken ct = default);

    /// <summary>
    /// Total indexed documents and the highest id present, for sizing the
    /// sitemap index.
    /// </summary>
    Task<(long Total, int MaxId)> GetCatalogueBoundsAsync(CancellationToken ct = default);
}

/// <summary>Facet keys returned by <see cref="IBookSearchRepository.SearchAsync"/>.</summary>
public static class BookFacetKeys
{
    public const string Category = "category";
    public const string Author = "author";
    public const string Publisher = "publisher";
    public const string Format = "format";
}
