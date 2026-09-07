using TBS.Web.DataAccess.Models;

namespace TBS.Web.DataAccess;

/// <summary>Affiliate click records kept for commission reconciliation.</summary>
public interface IAffiliateClickRepository
{
    /// <summary>
    /// Records a click. Idempotent on ClickId, so a retry after a timeout
    /// cannot inflate the click count the payout is argued from.
    /// </summary>
    Task RecordAsync(AffiliateClick click, CancellationToken ct = default);

    Task<AffiliateClick?> GetAsync(Guid clickId, CancellationToken ct = default);

    /// <summary>
    /// Clicks from one hashed address since a cut-off. Comparison is only valid
    /// within a single salt epoch, since the hash changes when the salt rotates.
    /// </summary>
    Task<int> CountRecentByIpHashAsync(
        byte[] ipHash, string saltEpoch, DateTime sinceUtc, CancellationToken ct = default);

    /// <summary>
    /// Clears the hashed address on rows older than the cut-off, retaining the
    /// financial record. The fraud-detection purpose expires long before the
    /// reconciliation one, and keeping the identifier past its usefulness is
    /// exactly what data-minimisation forbids.
    /// </summary>
    Task<int> PurgeIpHashesOlderThanAsync(DateTime cutoffUtc, CancellationToken ct = default);
}
