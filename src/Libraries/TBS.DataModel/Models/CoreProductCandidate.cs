namespace TBS.DataModel.Models;

/// <summary>
/// A tentative, unconfirmed book candidate awaiting either enough independent merchant
/// corroboration (FilterSettings.CandidateAutoPromoteMerchantCount) or manual operator approval
/// before being promoted into a real CoreProduct. Kept in a separate table from CoreProduct so
/// downstream consumers (Elasticsearch sync, public API) that query core_products never need to
/// remember to filter out unconfirmed data.
/// </summary>
public class CoreProductCandidate
{
    public int      Id                          { get; set; }
    public string   Title                       { get; set; } = string.Empty;
    public string?  Isbn13                       { get; set; }
    public string?  Publisher                    { get; set; }
    public string?  Category                     { get; set; }
    public string?  CoverImageUrl                { get; set; }
    public string?  Description                  { get; set; }

    /// <summary>Count of distinct merchant_products rows currently attached to this candidate.</summary>
    public int      ContributingMerchantCount     { get; set; }

    public CandidateStatus Status                 { get; set; } = CandidateStatus.PendingReview;

    public DateTime CreatedAt                       { get; set; }
    public DateTime UpdatedAt                        { get; set; }
}

/// <summary>Stored as smallint - same storage/perf reasoning as CorrelationStatus/PublicationStatus.</summary>
public enum CandidateStatus : short
{
    PendingReview = 0,
    Approved      = 1,
    Rejected      = 2,
}
