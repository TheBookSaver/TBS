namespace TBS.DataModel.Settings;

/// <summary>
/// A partial, nullable-everything override of <see cref="CorrelationSettings"/> used at the
/// merchant-feed and merchant tiers. A null field means "inherit from the parent tier"; a
/// non-null field overrides the parent tier's value entirely.
/// </summary>
/// <remarks>
/// Three rows of this shape exist in PostgreSQL:
///   - correlation_settings: exactly one row, the global baseline (all fields effectively
///     non-null; modeled by <see cref="CorrelationSettings"/> directly, not this type).
///   - merchant_correlation_settings: zero or one row per merchant_id.
///   - merchant_feed_correlation_settings: zero or one row per merchant_feed_id.
/// See <see cref="CorrelationSettingsResolver"/> in TBS.DataAccess.PostgreSQL for how these are
/// merged into an effective <see cref="CorrelationSettings"/> (precedence: merchant > feed > global).
/// </remarks>
public class CorrelationSettingsOverride
{
    public double? CorrelationAutoThreshold          { get; set; }
    public double? NewCoreProductThreshold           { get; set; }
    public int?    CandidateAutoPromoteMerchantCount { get; set; }
}
