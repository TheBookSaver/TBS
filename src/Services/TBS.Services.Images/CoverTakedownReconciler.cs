using Microsoft.Extensions.Logging;
using TBS.DataAccess.PostgreSQL;

namespace TBS.Services.Images;

/// <summary>
/// Carries takedown decisions from the database to the storage volume.
///
/// The admin tool can only set a flag - it has no access to the bind mount, which belongs to
/// this service. Without this reconciler a takedown would stop the cover being re-acquired
/// but leave the already-stored original and variants on disk indefinitely, which is not a
/// takedown in any sense a merchant would accept.
/// </summary>
public sealed class CoverTakedownReconciler(
    ICoverCandidateRepository candidates,
    ICoverStore store,
    ILogger<CoverTakedownReconciler> logger)
{
    public async Task<int> ReconcileAsync(int limit, CancellationToken ct = default)
    {
        var pending = await candidates.GetCoversPendingTakedownAsync(limit, ct).ConfigureAwait(false);
        if (pending.Count == 0) return 0;

        var removed = 0;
        foreach (var item in pending)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                // Bytes first, then the record. If this is interrupted between the two, the
                // next cycle simply retries: DeleteAsync tolerates already-missing files, so
                // the operation is idempotent. The reverse order would drop the record while
                // leaving orphaned bytes that nothing would ever look for again.
                await store.DeleteAsync(item.CoreProductId, ct).ConfigureAwait(false);
                await candidates.DeleteAcquisitionAsync(item.CoreProductId, ct).ConfigureAwait(false);

                removed++;

                logger.LogWarning(
                    "Takedown applied: removed stored cover for core product {CoreProductId} " +
                    "(candidate {CandidateId})",
                    item.CoreProductId, item.CoverCandidateId);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Left pending deliberately - it will be retried next cycle rather than being
                // silently dropped, because an unhonoured takedown is the expensive failure.
                logger.LogError(ex,
                    "Failed to remove stored cover for core product {CoreProductId} during takedown",
                    item.CoreProductId);
            }
        }

        return removed;
    }
}
