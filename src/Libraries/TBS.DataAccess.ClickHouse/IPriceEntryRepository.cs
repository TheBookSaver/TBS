using TBS.DataModel.Models;

namespace TBS.DataAccess.ClickHouse
{
    public interface IPriceEntryRepository
    {
        Task InsertBatchAsync(IReadOnlyCollection<PriceEntry> entries, CancellationToken ct = default);

        /// <summary>
        /// Returns the current cheapest offer for every CoreProduct that saw a price
        /// observation strictly after <paramref name="after"/>.
        ///
        /// Only products whose prices actually moved are returned, so the Elasticsearch
        /// price sync touches the minimum number of documents. Note the aggregate is over
        /// *all* offers for those products, not just the new observations â€” the cheapest
        /// price can change because a different merchant's older offer is now the lowest.
        ///
        /// Ordered by (recorded_at, id) so the caller can page with a keyset cursor.
        /// </summary>
        /// <param name="after">Exclusive lower bound on <c>recorded_at</c>.</param>
        /// <param name="afterId">Keyset tiebreaker for rows sharing the same timestamp.</param>
        /// <param name="limit">Maximum rows to return.</param>
        Task<IReadOnlyList<ProductMinPrice>> GetMinPricesChangedAfterAsync(
            DateTime after, int afterId = 0, int limit = 2000, CancellationToken ct = default);
    }
}
