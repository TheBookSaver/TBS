using Microsoft.Extensions.Options;
using TBS.DataAccess.PostgreSQL;
using TBS.ServiceDefaults.Options;
using TBS.Workers;

namespace TBS.Services.Images;

/// <summary>
/// Drives cover acquisition: one batch of products per cycle, backfill then incremental.
///
/// ADR-0028 asks for backfill ordered by expected demand so the site is usable long before
/// the tail completes. This worker pages by core product id instead, because no popularity
/// signal exists to order by yet. That is a known and deliberate shortfall, not an oversight:
/// the ordering swaps out in the repository query once a demand signal exists, without
/// touching this loop.
/// </summary>
public sealed class Worker(
    ICoverCandidateRepository candidates,
    CoverAcquisitionService acquisition,
    CoverTakedownReconciler takedowns,
    CoverPlaceholderGenerator placeholders,
    IOptions<WorkerOptions> workerOptions,
    ILogger<Worker> logger) : PollingWorkerBase(workerOptions, logger)
{
    private int _lastCoreProductId;
    private long _lastMerchantProductId;

    /// <summary>
    /// Placeholders are written once at startup rather than per cycle. Without them nginx's
    /// fallback 404s, so a coverless product would render a broken image instead of a
    /// neutral one - and that only shows up in the browser, never in this service's logs.
    /// </summary>
    protected override Task InitialiseAsync(CancellationToken cancellationToken) =>
        placeholders.EnsureAsync(cancellationToken);

    protected override async Task ExecuteCycleAsync(CancellationToken cancellationToken)
    {
        // Takedowns first, ahead of any acquisition work. A pending takedown means bytes are
        // on disk that a merchant has asked us to remove, which outranks fetching new covers.
        await takedowns.ReconcileAsync(Options.BatchSize, cancellationToken).ConfigureAwait(false);

        // Harvest next: acquisition can only ever see candidates that already exist, so a
        // cycle that acquires before harvesting is always one cycle behind the catalogue.
        var harvest = await candidates
            .HarvestCandidatesAsync(_lastMerchantProductId, Options.BatchSize, cancellationToken)
            .ConfigureAwait(false);

        if (harvest.LastMerchantProductId > _lastMerchantProductId)
            _lastMerchantProductId = harvest.LastMerchantProductId;
        else
            _lastMerchantProductId = 0; // end of merchant_products; rescan for newly correlated rows

        // Reloaded every cycle: permission is a legal fact that an operator may revoke, and a
        // long-running crawl must not keep re-hosting on a stale grant.
        var permitted = await candidates
            .GetRehostingPermittedMerchantIdsAsync(cancellationToken)
            .ConfigureAwait(false);

        if (permitted.Count == 0)
        {
            Logger.LogWarning(
                "No merchant permits cover re-hosting; nothing to acquire. " +
                "Set merchants.cover_rehosting_permitted for merchants whose agreement allows it.");
            return;
        }

        var batch = await candidates
            .GetNextProductIdsAsync(_lastCoreProductId, Options.BatchSize, cancellationToken)
            .ConfigureAwait(false);

        if (batch.Count == 0)
        {
            // End of the catalogue: restart the scan so products whose candidates arrived
            // after the last pass get picked up.
            _lastCoreProductId = 0;
            return;
        }

        var outcomes = new Dictionary<CoverAcquisitionOutcome, int>();
        foreach (var coreProductId in batch)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var outcome = await acquisition
                .AcquireAsync(coreProductId, permitted, CoverTier.LongTail, cancellationToken)
                .ConfigureAwait(false);

            outcomes[outcome] = outcomes.GetValueOrDefault(outcome) + 1;
            _lastCoreProductId = coreProductId;
        }

        // Reported as a breakdown rather than just a stored count. A cycle that stores nothing
        // is the normal steady state once the catalogue is covered, and is also what a broken
        // permission flag looks like; without the breakdown the two are indistinguishable.
        Logger.LogInformation(
            "Cover cycle complete: {Batch} products, {Breakdown}, watermark now {Watermark}",
            batch.Count,
            string.Join(", ", outcomes.OrderByDescending(o => o.Value).Select(o => $"{o.Key}={o.Value}")),
            _lastCoreProductId);
    }
}
