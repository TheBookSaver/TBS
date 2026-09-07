using Microsoft.AspNetCore.Identity;

namespace TBS.Web.Identity;

/// <summary>
/// Application user. Mirrors identity.users.
///
/// Keyed by Guid rather than the Identity default of string: the value is
/// referenced by uuid columns throughout web.*, and a non-sequential key is
/// safe to expose in a URL without leaking how many users exist or letting
/// anyone walk the range.
/// </summary>
public sealed class TbsUser : IdentityUser<Guid>
{
    /// <summary>Shown in the UI. Not unique, and never used to sign in.</summary>
    public string? DisplayName { get; set; }

    /// <summary>
    /// Currency the user chose for display. The merchant's native currency
    /// remains the authoritative price everywhere; this only selects the
    /// approximate secondary figure shown alongside it.
    /// </summary>
    public string? PreferredCurrency { get; set; }

    /// <summary>
    /// Region used to determine which merchants can ship to them. Stored on the
    /// account so the choice survives across devices, with the cookie acting as
    /// the anonymous equivalent.
    /// </summary>
    public string? PreferredCountry { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Consent for marketing email, which is separate from the cookie consent
    /// recorded in web.consent_records. Deliberately not merged with it: they
    /// are different purposes under different rules, and a single flag would
    /// make it impossible to honour one while withdrawing the other.
    /// </summary>
    public bool MarketingEmailOptIn { get; set; }
}
