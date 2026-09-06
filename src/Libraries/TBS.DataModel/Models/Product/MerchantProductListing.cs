namespace TBS.DataModel.Models.Product;

/// <summary>
/// A promoted merchant product listing, persisted in PostgreSQL. Written by TBS.Services.LakeProcessor after
/// filtering raw ClickHouse merchant_products rows, and read/updated by TBS.Services.Correlation as it matches
/// listings against the curated core_products catalog. See M0008_CreateMerchantProductListings for
/// the full upsert/merge semantics.
/// </summary>
public class MerchantProductListing
{
    public long     Id                     { get; set; }
    public int      MerchantId             { get; set; }
    public string   ExternalId             { get; set; } = string.Empty;

    // Volatile fields - always overwritten on promotion
    public string   Title                  { get; set; } = string.Empty;
    public string?  Availability           { get; set; }
    public decimal  Price                  { get; set; }
    public string   Currency               { get; set; } = "GBP";
    public decimal? SalePrice              { get; set; }

    // Enrichment fields - merged via COALESCE(new, existing) on promotion
    public string?  Description            { get; set; }
    public string?  Link                   { get; set; }
    public string?  ImageLink              { get; set; }
    public string?  Gtin                   { get; set; }
    public string?  Mpn                    { get; set; }
    public string?  Brand                  { get; set; }
    public string?  Condition              { get; set; }
    public bool?    IsAdult                { get; set; }
    public string?  GoogleProductCategory  { get; set; }
    public string?  ProductType            { get; set; }
    public string?  ItemGroupId            { get; set; }

    /// <summary>
    /// Flat JSON object keyed by attribute name (see XmlFeedParser.BuildProductDetailJson).
    /// Merged via PostgreSQL's native jsonb "||" operator on promotion.
    /// </summary>
    public string   ProductDetailJson      { get; set; } = "{}";

    // Recomputed by the promotion/filter pipeline every cycle
    public int      SellRank               { get; set; }

    /// <summary>
    /// Stamped once at first promotion from the feed's seller field (or merchant name as fallback).
    /// Never updated after the row is created. Null if the feed provides no seller information.
    /// </summary>
    public string?  SellerName             { get; set; }

    /// <summary>Price at first promotion time. Same stamp-once semantics as SellerName.</summary>
    public decimal? SellerPrice            { get; set; }

    /// <summary>Manual-only publishing gate. Defaults to true; never touched by automated promotion.</summary>
    public bool     IsActive               { get; set; } = true;

    /// <summary>Written only by TBS.Services.Correlation.</summary>
    public CorrelationStatus CorrelationStatus { get; set; } = CorrelationStatus.Pending;

    public int?      CoreProductId          { get; set; }

    /// <summary>
    /// Set when this listing has been tentatively matched to a CoreProductCandidate (the
    /// 'ambiguous middle zone' outcome), mutually exclusive with CoreProductId. Cleared and
    /// replaced by CoreProductId once the candidate is promoted.
    /// </summary>
    public int?      CandidateCoreProductId { get; set; }

    public DateTime? CorrelatedAt           { get; set; }

    public DateTime FirstPromotedAt        { get; set; }

    /// <summary>Informational only - updated whenever the product appears in a promoted cycle. Never triggers auto-deactivation.</summary>
    public DateTime LastSeenAt             { get; set; }

    public DateTime CreatedAt              { get; set; }
    public DateTime UpdatedAt              { get; set; }
}

/// <summary>
/// Stored as smallint in PostgreSQL (see M0008_CreateMerchantProductListings) rather than text, for
/// storage and index/query performance at the expected multi-hundred-million-row scale. This is a
/// fixed, code-driven state machine (not admin-editable reference data), so a smallint + enum is
/// appropriate here rather than a lookup table (contrast with contact_roles, which genuinely needs
/// to be editable via TBS.Admin).
/// </summary>
public enum CorrelationStatus : short
{
    Pending            = 0,
    AutoCorrelated     = 1,
    ApprovedByOperator = 2,
    RejectedByOperator = 3,

    /// <summary>Attached to a CoreProductCandidate (see CandidateCoreProductId), awaiting promotion.</summary>
    PendingCandidate   = 4,

    /// <summary>Ambiguous match â€” held for operator review. Will not be re-processed automatically.</summary>
    Queued             = 5,
}
