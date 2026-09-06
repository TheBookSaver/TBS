namespace TBS.DataAccess.Elastic;

public interface IBookIndexRepository
{
    /// <summary>Ensures the "books" index exists with the correct mapping (idempotent).</summary>
    Task EnsureIndexAsync(CancellationToken ct = default);

    /// <summary>Bulk-upserts (index) a batch of documents. Uses the CoreProduct id as _id.</summary>
    Task<int> BulkUpsertAsync(IReadOnlyList<BookDocument> documents, CancellationToken ct = default);

    /// <summary>
    /// Reads the currently-indexed min price for the given CoreProduct ids.
    ///
    /// This is what makes <c>price_change</c> safe: the delta is always computed against
    /// the value that was last *written* to Elasticsearch, never against the previously
    /// observed price. Comparing against the last observation would let a series of small
    /// movements each fall below any future threshold while the cumulative error grew
    /// without bound.
    ///
    /// Ids with no existing document are simply absent from the result.
    /// </summary>
    Task<IReadOnlyDictionary<int, decimal?>> GetCurrentMinPricesAsync(
        IReadOnlyCollection<int> coreProductIds, CancellationToken ct = default);

    /// <summary>
    /// Applies price-only partial updates, leaving all metadata fields untouched.
    ///
    /// Uses a partial update rather than a full re-index so that the price sync path
    /// cannot clobber title/brand/category written by the metadata sync path. Updates
    /// for documents that do not exist yet are skipped rather than creating a
    /// price-only document with no searchable metadata.
    /// </summary>
    /// <returns>The number of documents actually updated.</returns>
    Task<int> BulkUpdatePricesAsync(
        IReadOnlyList<BookPriceUpdate> updates, CancellationToken ct = default);
}
