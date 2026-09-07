namespace TBS.Web.Contracts.Consent;

/// <summary>
/// The visitor's current cookie consent state.
///
/// "Strictly necessary" is deliberately absent. Those cookies are exempt from
/// consent, and presenting them as a toggle would imply a choice that does not
/// exist — regulators treat that as a dark pattern.
/// </summary>
/// <param name="Analytics">Consent for analytics cookies and click tracking.</param>
/// <param name="Marketing">Consent for marketing cookies.</param>
/// <param name="PolicyVersion">
/// Banner version the decision was made against. When this differs from the
/// current version the banner reappears, which is what forces re-consent after
/// processing purposes change.
/// </param>
/// <param name="DecidedAt">When the decision was recorded, or null if never.</param>
public sealed record ConsentStateDto(
    bool Analytics,
    bool Marketing,
    string? PolicyVersion,
    DateTime? DecidedAt)
{
    /// <summary>
    /// The state applied when no decision has been recorded.
    ///
    /// Everything off. Consent must be opt-in, and pre-ticked or assumed
    /// consent is explicitly non-compliant, so this is the only safe default.
    /// </summary>
    public static ConsentStateDto None { get; } = new(false, false, null, null);
}

/// <summary>Records a consent decision.</summary>
/// <param name="Analytics">Whether analytics cookies are permitted.</param>
/// <param name="Marketing">Whether marketing cookies are permitted.</param>
public sealed record SaveConsentRequest(bool Analytics, bool Marketing);
