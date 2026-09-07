namespace TBS.Web.DataAccess.Models;

/// <summary>
/// One cookie/analytics consent decision. Mirrors web.consent_records.
///
/// Rows are never updated. A change of mind, including withdrawal, is a new
/// row; the most recent row for a subject is the effective decision.
/// </summary>
public sealed class ConsentRecord
{
    public long Id { get; set; }

    /// <summary>
    /// Pseudonymous id from the consent cookie. Present for anonymous visitors,
    /// who are the majority and who must still be able to grant and withdraw.
    /// </summary>
    public Guid SubjectId { get; set; }

    /// <summary>Set once the visitor signs in, attributing an earlier anonymous decision.</summary>
    public Guid? UserId { get; set; }

    /// <summary>
    /// Identifies the banner text in force at the time. Bumping it forces
    /// re-consent, which is required when processing purposes change.
    /// </summary>
    public string PolicyVersion { get; set; } = string.Empty;

    public bool Analytics { get; set; }
    public bool Marketing { get; set; }

    /// <summary>
    /// ISO 3166-1 alpha-2, derived from the IP at request time and then
    /// discarded. Establishes which regime applied — UK GDPR, EU GDPR, neither.
    /// </summary>
    public string? CountryCode { get; set; }

    public string? UserAgent { get; set; }
    public DateTime GrantedAt { get; set; }

    /// <summary>
    /// True when no non-essential cookie may be set. Strictly necessary cookies
    /// are exempt from consent and are deliberately not represented here.
    /// </summary>
    public bool DeniesAll => !Analytics && !Marketing;
}
