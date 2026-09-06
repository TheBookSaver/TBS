namespace TBS.DataModel.Models;

/// <summary>
/// One outbound click from a product page to a merchant, written to ClickHouse B
/// The Book Saver_rt.click_events by TBS.Services.CoreApi's /out redirect.
///
/// <see cref="ClickId"/> is embedded in the affiliate transaction_id sent to the
/// network, which is what allows their conversion reports to be reconciled against
/// our own independent record of what was clicked, when, and at what displayed price.
/// </summary>
public class ClickEvent
{
    /// <summary>Unique click identifier; also forms part of the affiliate sub-ID.</summary>
    public string   ClickId       { get; set; } = string.Empty;

    public long     CoreProductId { get; set; }
    public int      MerchantId    { get; set; }
    public string   ExternalId    { get; set; } = string.Empty;

    /// <summary>Price displayed to the user at click time â€” the evidence in a conversion dispute.</summary>
    public decimal  PriceShown    { get; set; }
    public string   Currency      { get; set; } = "GBP";

    public DateTime ClickedAt     { get; set; }
    public string?  SessionId     { get; set; }
    public string?  UserAgent     { get; set; }
    public string?  Referrer      { get; set; }

    /// <summary>Hashed client address. Never store the raw IP.</summary>
    public string?  IpHash        { get; set; }
}
