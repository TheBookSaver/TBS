namespace TBS.DataModel.Models.Contributor;

/// <summary>
/// A refused extraction. Recorded so that skipped data is countable and reviewable rather than
/// disappearing into a log - an unparsed contributor is a data problem worth surfacing, not noise.
/// </summary>
public class ContributorExtractionIssue
{
    public long                             Id                { get; set; }
    public long                             MerchantProductId { get; set; }
    public int?                             CoreProductId     { get; set; }
    public string                           AttributeKey      { get; set; } = string.Empty;
    public string?                          RawValue          { get; set; }
    public ContributorExtractionIssueReason Reason            { get; set; }

    /// <summary>Free-text detail for the operator, e.g. which separator was ambiguous.</summary>
    public string?                          Detail            { get; set; }

    public bool                             IsResolved        { get; set; }
    public DateTimeOffset                   CreatedAt         { get; set; }
}
