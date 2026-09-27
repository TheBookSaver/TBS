namespace TBS.DataModel.Models;

/// <summary>
/// One merchant's offer of a cover image for a core product. ADR-0028 makes product-to-image
/// a many-candidates-with-a-ranking relationship rather than a single column, because the
/// per-merchant re-hosting permission flag means the preferred candidate may be unusable and
/// the next one must be available to fall back to.
///
/// Candidates are retained even when not selected - that is the whole point of keeping them.
/// </summary>
public class CoreProductCoverCandidate
{
    public int      Id              { get; set; }
    public int      CoreProductId   { get; set; }
    public int      MerchantId      { get; set; }

    /// <summary>Merchant-supplied URL, as received. Crawl input, not a delivery URL.</summary>
    public string   SourceUrl       { get; set; } = string.Empty;

    /// <summary>Lower is preferred. The algorithm that assigns this is not specified by ADR-0028.</summary>
    public int      SelectionRank   { get; set; }

    /// <summary>
    /// Suppressed at a merchant's request. Flagged rather than deleted because the harvest
    /// re-derives candidates from merchant_products every cycle; a deleted row would simply
    /// reappear and be re-downloaded on the next pass.
    /// </summary>
    public bool     TakenDown       { get; set; }

    public DateTime? TakenDownAt    { get; set; }

    /// <summary>Free text: who asked, and on what grounds. Operational record, not a schema.</summary>
    public string?  TakenDownReason { get; set; }

    public DateTime CreatedAt       { get; set; }
    public DateTime UpdatedAt       { get; set; }
}
