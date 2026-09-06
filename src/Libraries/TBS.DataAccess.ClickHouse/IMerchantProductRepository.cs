using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TBS.DataModel.Models.Product;

namespace TBS.DataAccess.ClickHouse
{
    public interface IMerchantProductRepository
    {
        /// <summary>
        /// Bulk-inserts a batch of parsed products for a single ingestion run. Re-ingesting the
        /// same (merchant_id, external_id) pair is safe: the underlying ReplacingMergeTree
        /// eventually collapses duplicates, keeping the row with the newest ingested_at.
        /// </summary>
        Task InsertBatchAsync(IReadOnlyCollection<MerchantProduct> products, CancellationToken ct = default);

        Task<IReadOnlyList<MerchantProduct>> GetByMerchantIdAsync(int merchantId, int limit = 1000, CancellationToken ct = default);

        /// <summary>
        /// Streams every product for a merchant in keyset-paged batches, so a
        /// full-catalogue walk cannot silently stop at a row limit.
        ///
        /// Replaces the legacy pattern of calling GetByMerchantIdAsync with a
        /// 50,000-row cap: a merchant with more products than the cap had the
        /// remainder ignored on every cycle, with no warning. See
        /// docs/audit-findings.md section 2.4.
        /// </summary>
        IAsyncEnumerable<IReadOnlyList<MerchantProduct>> StreamByMerchantAsync(
            int merchantId, int batchSize, CancellationToken ct = default);

        /// <summary>
        /// Ingestion scan: correlated products ingested after <paramref name="cursor"/>,
        /// keyset-paged on (ingested_at, id). Returns with CoreProductId populated.
        /// Used by TBS.Services.PriceCollector's ingestion watermark path.
        /// </summary>
        Task<TBS.Workers.WatermarkPage<MerchantProduct>> GetIngestedAfterAsync(
            TBS.Workers.Watermark cursor, int batchSize, CancellationToken ct = default);

        /// <summary>
        /// Correlation scan: products whose mapping was added or updated after
        /// <paramref name="cursor"/>, keyset-paged on (mapped_at, id). Catches
        /// products correlated long after they were ingested, which the ingestion
        /// scan alone would never revisit.
        ///
        /// The returned cursor advances on mapped_at, the same column the query
        /// orders by. The legacy signature took a bare DateTime and left the caller
        /// to derive the next watermark, which is how it ended up advancing on
        /// ingested_at and never converging. See docs/audit-findings.md section 2.1.
        /// </summary>
        Task<TBS.Workers.WatermarkPage<MerchantProduct>> GetCorrelatedAfterAsync(
            TBS.Workers.Watermark cursor, int batchSize, CancellationToken ct = default);
    }
}
