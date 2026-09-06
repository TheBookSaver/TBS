using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TBS.DataAccess.ClickHouse;
using TBS.DataModel.Models;
using TBS.DataModel.Models.Product;
using TBS.ServiceDefaults.Options;
using TBS.Workers;

namespace TBS.Services.PriceCollector;

/// <summary>
/// Dual-watermark scan of ClickHouse A, writing price snapshots to ClickHouse B
/// price_entries. Both scans join against product_core_mapping so only
/// correlated products produce price entries: zero orphans by design.
///
/// Two scans are needed because a product can enter scope in two different ways:
/// <list type="bullet">
///   <item><b>Ingestion</b> — newly ingested rows that are already correlated.</item>
///   <item><b>Correlation</b> — rows correlated since the last run, which may
///   have been ingested long before the ingestion watermark and would otherwise
///   never be revisited.</item>
/// </list>
///
/// Both defects the legacy version carried are fixed structurally rather than
/// here in the worker:
/// <list type="bullet">
///   <item>The correlation cursor advanced on <c>ingested_at</c> while its query
///   ordered by <c>mapped_at</c>, so it could move backwards and never converge.
///   The repository now returns the cursor folded from the query's own ordering
///   column, so the worker cannot derive it from the wrong one.</item>
///   <item>Neither scan had an id tie-breaker, so rows sharing the boundary
///   timestamp beyond the batch limit were skipped permanently. Both scans now
///   page on a keyset cursor.</item>
/// </list>
/// See docs/audit-findings.md sections 2.1 and 2.2.
/// </summary>
public sealed class Worker(
    IMerchantProductRepository clickHouseA,
    IPriceEntryRepository priceEntries,
    WatermarkProcessor watermarks,
    IOptions<WorkerOptions> options,
    ILogger<Worker> logger) : PollingWorkerBase(options, logger)
{
    /// <summary>
    /// Watermark keys. These are persisted values, not just identifiers:
    /// changing one resets that scan to the beginning and triggers a full
    /// re-scan. See docs/naming-conventions.md.
    /// </summary>
    internal const string IngestionWatermarkKey = "TBS.Services.PriceCollector.Ingestion";

    internal const string CorrelationWatermarkKey = "TBS.Services.PriceCollector.Correlation";

    protected override string WorkerName => "PriceCollector";

    protected override async Task ExecuteCycleAsync(CancellationToken cancellationToken)
    {
        var ingested = await watermarks.ProcessAsync<MerchantProduct>(
            IngestionWatermarkKey,
            Options.BatchSize,
            clickHouseA.GetIngestedAfterAsync,
            WritePriceEntriesAsync,
            cancellationToken);

        var correlated = await watermarks.ProcessAsync<MerchantProduct>(
            CorrelationWatermarkKey,
            Options.BatchSize,
            clickHouseA.GetCorrelatedAfterAsync,
            WritePriceEntriesAsync,
            cancellationToken);

        if (ingested > 0 || correlated > 0)
        {
            Logger.LogInformation(
                "PriceCollector wrote {Total} price entries ({Ingested} newly ingested, {Correlated} newly correlated).",
                ingested + correlated, ingested, correlated);
        }
    }

    private Task WritePriceEntriesAsync(IReadOnlyList<MerchantProduct> products, CancellationToken ct) =>
        priceEntries.InsertBatchAsync(products.Select(ToEntry).ToList(), ct);

    /// <summary>
    /// core_product_id is embedded in each price_entries row at write time,
    /// which is what removes the need for a product_core_mapping table in
    /// ClickHouse B at all.
    /// </summary>
    private static PriceEntry ToEntry(MerchantProduct p) => new()
    {
        MerchantId = p.MerchantId,
        ExternalId = p.ExternalId,
        SellerName = p.SellerName,
        CoreProductId = p.CoreProductId,
        Price = p.Price,
        Currency = p.Currency,
        RecordedAt = p.IngestedAt == default ? DateTime.UtcNow : p.IngestedAt,
        // Already loaded as part of the ClickHouse A read, so this costs no
        // extra query.
        MerchantUrl = p.Link,
    };
}
