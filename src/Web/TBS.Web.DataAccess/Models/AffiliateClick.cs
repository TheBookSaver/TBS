namespace TBS.Web.DataAccess.Models;

/// <summary>
/// Durable record of an affiliate click-out, kept for commission
/// reconciliation. Mirrors web.affiliate_clicks.
///
/// The same event is also streamed to ClickHouse for analytics. This copy is
/// the financial source of truth, because ClickHouse accepts inserts
/// at-least-once and enforces no uniqueness — acceptable for trend reporting,
/// not for a payout dispute.
/// </summary>
public sealed class AffiliateClick
{
    /// <summary>
    /// Generated before the redirect and passed to the merchant as the
    /// sub-id/tracking parameter, so a reported conversion can be matched back
    /// to the click that produced it. Being the primary key also makes the
    /// insert idempotent if the write is retried.
    /// </summary>
    public Guid ClickId { get; set; }

    /// <summary>Null for anonymous visitors, and cleared if the account is later erased.</summary>
    public Guid? UserId { get; set; }

    public int ProductId { get; set; }
    public int MerchantId { get; set; }

    /// <summary>
    /// The offer exactly as displayed at click time. Retained because the
    /// merchant's price may move before the network reports back, and disputes
    /// turn on what the user was actually shown.
    /// </summary>
    public decimal? OfferPrice { get; set; }

    public string? OfferCurrency { get; set; }

    /// <summary>
    /// HMAC(secret, ip + salt_epoch). The address itself is never stored. The
    /// secret lives in configuration, never in the database — without it, the
    /// 2^32 IPv4 space makes any unsalted hash trivially reversible.
    /// </summary>
    public byte[]? IpHash { get; set; }

    /// <summary>
    /// Which weekly salt produced <see cref="IpHash"/>, e.g. "2026-W07". Stored
    /// explicitly rather than derived from CreatedAt so rows written either
    /// side of a rotation boundary are unambiguous.
    /// </summary>
    public string? SaltEpoch { get; set; }

    public string? CountryCode { get; set; }
    public DateTime CreatedAt { get; set; }
}
