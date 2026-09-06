namespace TBS.DataAccess.Elastic;

/// <summary>
/// Elasticsearch document for a CoreProduct in the "books" index.
/// The Id is stored as a string key in ES (_id field) and also as a field for filtering.
/// </summary>
public class BookDocument
{
    public int    Id          { get; set; }
    public string Name        { get; set; } = string.Empty;
    public string Barcode     { get; set; } = string.Empty;
    public string Brand       { get; set; } = string.Empty;
    public string Category    { get; set; } = string.Empty;
    public string ProductType { get; set; } = string.Empty;

    // â”€â”€ Bibliographic metadata â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    //
    // Added for the public website. All are optional: the correlation pipeline
    // fills them opportunistically from merchant feeds, which are inconsistent,
    // so every consumer must tolerate empty values rather than assuming they
    // are populated.

    /// <summary>
    /// Contributing authors. A list rather than a single field because
    /// anthologies, co-authors and translated works routinely have several, and
    /// collapsing them to one string would make the author facet wrong for
    /// exactly the titles where it matters most.
    /// </summary>
    public List<string> Authors { get; set; } = [];

    /// <summary>Publisher. Filterable, but deliberately not an indexable landing page.</summary>
    public string Publisher { get; set; } = string.Empty;

    /// <summary>
    /// Marketing description. Indexed for search but low-weighted: descriptions
    /// are merchant-supplied and often keyword-stuffed, so letting them compete
    /// with the title would surface poor matches.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Category path from broadest to narrowest, e.g.
    /// ["Books", "Fiction", "Science Fiction"]. Drives on-page breadcrumbs and
    /// the BreadcrumbList structured data, which Google renders in place of the
    /// raw URL in results.
    /// </summary>
    public List<string> Breadcrumbs { get; set; } = [];

    /// <summary>ISBN-13 where known. Emitted as gtin13 in Product structured data.</summary>
    public string Isbn { get; set; } = string.Empty;

    /// <summary>Year of publication. Null when unknown; 0 is never used as a sentinel.</summary>
    public int? PublicationYear { get; set; }

    /// <summary>Binding, e.g. "paperback", "hardcover", "ebook", "audiobook".</summary>
    public string Format { get; set; } = string.Empty;

    /// <summary>ISO 639-1 language of the text itself, not of the listing.</summary>
    public string Language { get; set; } = string.Empty;

    public int? PageCount { get; set; }

    /// <summary>Cover image URL. Empty falls back to a generated placeholder.</summary>
    public string ImageUrl { get; set; } = string.Empty;

    /// <summary>
    /// URL slug for /book/{slug}-{id}. Stored rather than derived at render
    /// time so the canonical URL is decided once, on write. Deriving it per
    /// request would let a title correction silently change a live URL.
    /// </summary>
    public string Slug { get; set; } = string.Empty;

    /// <summary>
    /// When the book entered the catalogue. Backs the "Newest" sort. Distinct
    /// from PublicationYear: a 1937 first edition added last week is new to the
    /// site, which is what that sort is about.
    /// </summary>
    public DateTime? AddedAt { get; set; }

    /// <summary>
    /// Merchants currently offering the book. Denormalised so the results grid
    /// can show "12 offers" without touching ClickHouse.
    /// </summary>
    public int OfferCount { get; set; }

    /// <summary>
    /// ISO 4217 currency of <see cref="MinPrice"/>.
    ///
    /// Explicit rather than assumed. With merchants in more than one country a
    /// bare number is ambiguous, and silently treating every amount as one
    /// currency would produce nonsensical sorts and plausible-looking wrong
    /// prices.
    /// </summary>
    public string Currency { get; set; } = string.Empty;


    // â”€â”€ Price metadata â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    //
    // These exist purely to make price a *sortable and filterable* dimension inside
    // Elasticsearch. They are NOT the authoritative price: the product detail page
    // reads live offers from ClickHouse B. Treating them as sort/filter metadata is
    // what makes eventual consistency acceptable here â€” a briefly stale sort key is
    // harmless, whereas a briefly stale displayed price would not be.
    //
    // Keeping only the *minimum* (rather than every merchant offer) is deliberate:
    // the document is rewritten only when the cheapest offer moves, not on every
    // price tick, which keeps Lucene segment churn low at catalogue scale.

    /// <summary>
    /// Cheapest current offer across all merchants. Null when the product has no
    /// priced offers yet. Enables sort by price, "cheapest offer in range" filters
    /// (the semantics users actually expect) and price histogram facets.
    /// </summary>
    public decimal? MinPrice { get; set; }

    /// <summary>
    /// Signed delta between the current <see cref="MinPrice"/> and the value that was
    /// last written to Elasticsearch. Negative means the price dropped.
    ///
    /// Computed against the *last written* value rather than the previously observed
    /// one, so repeated small movements cannot accumulate into unbounded drift.
    ///
    /// Note this is relative to the previous write, not a fixed time window â€” it
    /// supports a "price dropped" badge, but not a "cheapest in 30 days" claim.
    /// That requires the full history in ClickHouse B.
    /// </summary>
    public decimal? PriceChange { get; set; }

    /// <summary>When <see cref="MinPrice"/> was last recalculated. Useful for freshness display and debugging.</summary>
    public DateTime? PriceUpdatedAt { get; set; }
}
