using TBS.DataModel.Models;

namespace TBS.DataAccess.ClickHouse
{
    public interface IPriceEntryRepository
    {
        Task InsertBatchAsync(IReadOnlyCollection<PriceEntry> entries, CancellationToken ct = default);

        /// <summary>
        /// Returns the current cheapest offer for every CoreProduct that saw a price
        /// observation strictly after <paramref name="cursor"/>.
        ///
        /// Only products whose prices actually moved are returned, so the Elasticsearch
        /// price sync touches the minimum number of documents. Note the aggregate is over
        /// *all* offers for those products, not just the new observations: the cheapest
        /// price can change because a different merchant's older offer is now the lowest.
        ///
        /// Keyset-paged on (recorded_at, id). This query was already correct in the legacy
        /// solution; it now returns the cursor alongside the page so the caller cannot
        /// derive the next position from the wrong column.
        /// </summary>
        /// <param name="cursor">Exclusive keyset position to read after.</param>
        /// <param name="batchSize">Maximum rows to return.</param>
        Task<TBS.Workers.WatermarkPage<ProductMinPrice>> GetMinPricesChangedAfterAsync(
            TBS.Workers.Watermark cursor, int batchSize = 2000, CancellationToken ct = default);
    }
}
