using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TBS.DataAccess.ClickHouse;
using TBS.DataAccess.Elastic;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models;
using TBS.ServiceDefaults.Options;
using TBS.Workers;

namespace TBS.Services.ElasticSync;

/// <summary>
/// Keeps the Elasticsearch books index in step with the rest of the pipeline via
/// two independent watermark-driven paths:
/// <list type="number">
///   <item><b>Metadata</b> — CoreProducts from PostgreSQL, keyed on
///   <c>core_products.updated_at</c>.</item>
///   <item><b>Prices</b> — the cheapest offer from ClickHouse B, keyed on
///   <c>price_entries.recorded_at</c>.</item>
/// </list>
///
/// They are separate because <c>core_products.updated_at</c> does not move when
/// a price changes, so a single watermark would never notice price movement.
///
/// The price fields in the index are sort and filter metadata only. Authoritative
/// prices are read live from ClickHouse B by the product detail page, which is
/// what makes eventual consistency acceptable here: a briefly stale sort key is
/// harmless, a briefly stale displayed price is not.
///
/// This service's legacy implementation was the one that paged correctly, and
/// WatermarkProcessor was generalised from it. Porting it is therefore mostly
/// deletion: the keyset arithmetic it hand-rolled now lives in the foundation.
/// </summary>
public sealed class Worker(
    ICoreProductRepository coreProducts,
    IPriceEntryRepository priceEntries,
    IBookIndexRepository bookIndex,
    WatermarkProcessor watermarks,
    IOptions<WorkerOptions> options,
    ILogger<Worker> logger) : PollingWorkerBase(options, logger)
{
    internal const string MetadataWatermarkKey = "TBS.Services.ElasticSync.Metadata";

    internal const string PriceWatermarkKey = "TBS.Services.ElasticSync.Prices";

    protected override string WorkerName => "ElasticSync";

    protected override Task InitialiseAsync(CancellationToken cancellationToken) =>
        bookIndex.EnsureIndexAsync(cancellationToken);

    protected override async Task ExecuteCycleAsync(CancellationToken cancellationToken)
    {
        var indexed = await SyncMetadataAsync(cancellationToken);
        var priced = await SyncPricesAsync(cancellationToken);

        if (indexed > 0 || priced > 0)
        {
            Logger.LogInformation(
                "ElasticSync: {Indexed} book documents indexed, {Priced} price rows applied.",
                indexed, priced);
        }
    }

    private Task<int> SyncMetadataAsync(CancellationToken ct) =>
        watermarks.ProcessAsync<CoreProduct>(
            MetadataWatermarkKey,
            Options.BatchSize,
            async (cursor, batchSize, token) =>
            {
                var products = await coreProducts.GetAfterWatermarkAsync(
                    cursor.Timestamp, (int)cursor.AfterId, batchSize, token);

                var next = WatermarkProcessor.CursorAfter(cursor, products, p => p.UpdatedAt, p => p.Id);
                return new WatermarkPage<CoreProduct>(products, next);
            },
            async (products, token) =>
            {
                await bookIndex.BulkUpsertAsync(products.Select(ToDocument).ToList(), token);
            },
            ct);

    /// <summary>
    /// Projects the cheapest ClickHouse B offer onto each book document.
    ///
    /// Only documents whose minimum actually moved are written, so the index is
    /// not churned by price ticks that leave the cheapest offer unchanged. The
    /// change is measured against the value currently in Elasticsearch rather
    /// than against the previous observation, so a run of small movements cannot
    /// accumulate into unbounded drift.
    /// </summary>
    private Task<int> SyncPricesAsync(CancellationToken ct) =>
        watermarks.ProcessAsync<ProductMinPrice>(
            PriceWatermarkKey,
            Options.BatchSize,
            priceEntries.GetMinPricesChangedAfterAsync,
            async (changed, token) =>
            {
                var current = await bookIndex.GetCurrentMinPricesAsync(
                    changed.Select(c => c.Id).ToList(), token);

                var updates = new List<BookPriceUpdate>(changed.Count);

                foreach (var c in changed)
                {
                    current.TryGetValue(c.Id, out var previous);

                    if (previous == c.MinPrice)
                    {
                        continue;
                    }

                    updates.Add(new BookPriceUpdate(
                        CoreProductId: c.Id,
                        MinPrice: c.MinPrice,
                        PriceChange: previous is null ? null : c.MinPrice - previous.Value,
                        PriceUpdatedAt: c.RecordedAt));
                }

                if (updates.Count > 0)
                {
                    await bookIndex.BulkUpdatePricesAsync(updates, token);
                }
            },
            ct);

    private static BookDocument ToDocument(CoreProduct p) => new()
    {
        Id = p.Id,
        Name = p.Name,
        Barcode = p.Barcode,
        Brand = p.Brand,
        Category = p.Category,
        ProductType = p.ProductType,
    };
}
