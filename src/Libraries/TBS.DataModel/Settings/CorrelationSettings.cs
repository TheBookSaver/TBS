namespace TBS.DataModel.Settings;

/// <summary>
/// Correlation-stage thresholds used by TBS.Services.Correlation after a product has already been promoted
/// into the curated PostgreSQL merchant_products table. Split out from the old FilterSettings
/// (which mixed pre-promotion selection criteria with post-promotion correlation thresholds) - see
/// TBS.DataModel.Models.Rules.PromotionRule for the pre-promotion selection rule system.
/// </summary>
public class CorrelationSettings
{
    public double CorrelationAutoThreshold { get; set; } = 0.90;

    /// <summary>
    /// Below this confidence score (and when no reasonable candidate exists at all), a pending
    /// listing is treated as "no match" and a brand-new CoreProduct is created automatically
    /// rather than queuing it for operator review. Between this and CorrelationAutoThreshold, the
    /// listing stays Pending for manual operator review.
    /// </summary>
    public double NewCoreProductThreshold  { get; set; } = 0.40;

    /// <summary>
    /// Once a core_product_candidates row's contributing_merchant_count reaches this value, it is
    /// automatically promoted to a real CoreProduct (in addition to manual operator approval).
    /// </summary>
    public int    CandidateAutoPromoteMerchantCount { get; set; } = 3;
}
