using TBS.DataModel.Models;

namespace TBS.DataAccess.PostgreSQL
{
    public interface ICoreProductRepository
    {
        /// <summary>Exact match fast-path (ISBN/barcode equality is a definitive signal).</summary>
        Task<CoreProduct?> GetByBarcodeAsync(string barcode, CancellationToken ct = default);

        /// <summary>
        /// Batch lookup: returns a dictionary of barcode â†’ CoreProduct for all matching barcodes.
        /// Missing barcodes are simply absent from the result. Used by BarcodeExactAlgorithm.
        /// </summary>
        Task<IReadOnlyDictionary<string, CoreProduct>> GetByBarcodesAsync(
            IReadOnlyCollection<string> barcodes, CancellationToken ct = default);

        /// <summary>
        /// Narrows the fuzzy-matching candidate pool by brand OR product type.
        /// </summary>
        Task<IReadOnlyList<CoreProduct>> GetCandidatesAsync(
            string? brand, string? productType, int limit = 200, CancellationToken ct = default);

        /// <summary>
        /// Inserts a new CoreProduct. If the barcode already exists (concurrent insert race),
        /// returns the id of the existing CoreProduct rather than throwing.
        /// </summary>
        Task<int> InsertAsync(CoreProduct product, CancellationToken ct = default);

        /// <summary>
        /// Returns all active CoreProducts whose updated_at is strictly after <paramref name="after"/>.
        /// Used by TBS.Services.ElasticSync for incremental watermark-based indexing.
        /// </summary>
        Task<IReadOnlyList<CoreProduct>> GetAfterWatermarkAsync(
            DateTime after, int afterId = 0, int limit = 2000, CancellationToken ct = default);
    }
}
