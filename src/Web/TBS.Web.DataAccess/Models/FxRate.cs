namespace TBS.Web.DataAccess.Models;

/// <summary>
/// A cached ECB daily reference rate. Mirrors web.fx_rates.
///
/// Used only to render an approximate secondary figure beside the merchant's
/// authoritative native price. It is never the price the user pays.
/// </summary>
public sealed class FxRate
{
    public long Id { get; set; }

    public string BaseCurrency { get; set; } = string.Empty;
    public string QuoteCurrency { get; set; } = string.Empty;

    public decimal Rate { get; set; }

    /// <summary>
    /// The ECB's publication date, not our fetch time. The ECB publishes on
    /// working days only, so a rate being a few days old across a weekend or
    /// holiday is normal rather than a fault.
    /// </summary>
    public DateOnly EcbDate { get; set; }

    public DateTime FetchedAt { get; set; }
}
