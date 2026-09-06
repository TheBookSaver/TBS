using TBS.DataModel.Models.Product;

namespace TBS.DataAccess.PostgreSQL
{
    public interface IMerchantProductListingRepository
    {
        /// <summary>
        /// Upserts a batch of promoted listings. Volatile fields are always overwritten, enrichment
        /// fields are merged via COALESCE(new, existing), product_detail_json is merged via jsonb "||",
        /// and correlation_status/core_product_id/correlated_at/is_active are never touched here.
        /// See M0008_CreateMerchantProductListings for full semantics.
        /// </summary>
        Task PromoteBatchAsync(IReadOnlyCollection<MerchantProductListing> listings, CancellationToken ct = default);

        Task<IReadOnlyList<MerchantProductListing>> GetByCorrelationStatusAsync(
            CorrelationStatus correlationStatus, int limit = 500, CancellationToken ct = default);

        Task<MerchantProductListing?> GetByIdAsync(long id, CancellationToken ct = default);

        /// <summary>
        /// Batch-looks-up existing correlation_status for a set of external_ids belonging to one
        /// merchant, keyed by external_id. Used by TBS.Services.LakeProcessor to decide which candidates are
        /// already correlated (and should bypass filtering) vs. brand-new/unmatched.
        /// </summary>
        Task<IReadOnlyDictionary<string, CorrelationStatus>> GetCorrelationStatusesAsync(
            int merchantId, IReadOnlyCollection<string> externalIds, CancellationToken ct = default);

        /// <summary>Called only by TBS.Services.Correlation to record a correlation decision.</summary>
        Task SetCorrelationAsync(long id, CorrelationStatus correlationStatus, int? coreProductId, CancellationToken ct = default);

        /// <summary>Manual-only publishing toggle, invoked from TBS.Admin.</summary>
        Task SetActiveAsync(long id, bool isActive, CancellationToken ct = default);

        /// <summary>
        /// Returns listings that were correlated (core_product_id IS NOT NULL) after
        /// <paramref name="afterUtc"/>. Used by TBS.Services.CorrelationSync catch-up to sync new
        /// correlations to ClickHouse A product_core_mapping.
        /// </summary>
        Task<IReadOnlyList<MerchantProductListing>> GetCorrelatedAfterAsync(
            DateTime afterUtc, int limit, CancellationToken ct = default);

        /// <summary>
        /// Looks up core_product_id for a set of (merchant_id, external_id) pairs.
        /// Only returns pairs that are already correlated (core_product_id IS NOT NULL).
        /// </summary>
        Task<IReadOnlyDictionary<(int MerchantId, string ExternalId), int>> GetCoreProductIdsAsync(
            IReadOnlyCollection<(int MerchantId, string ExternalId)> pairs, CancellationToken ct = default);
    }
}
