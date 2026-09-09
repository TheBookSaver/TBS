using TBS.DataAccess.ClickHouse;
using TBS.DataModel.Models.Product;
using TBS.Workers;

namespace TBS.EndToEnd.Tests.Fakes;

/// <summary>
/// In-memory stand-in for the ClickHouse <c>merchant_products</c> table.
///
/// Captures each batch separately rather than flattening them, so the test can
/// assert on batching behaviour and not merely on the final contents. Only the
/// write and read paths the walking skeleton uses are implemented; the
/// watermark scans belong to PriceCollector and CorrelationSync and are not
/// part of this journey.
/// </summary>
internal sealed class InMemoryMerchantProductRepository : IMerchantProductRepository
{
    private readonly List<IReadOnlyCollection<MerchantProduct>> _batches = [];

    /// <summary>Every batch handed to <see cref="InsertBatchAsync"/>, in order.</summary>
    public IReadOnlyList<IReadOnlyCollection<MerchantProduct>> Batches => _batches;

    /// <summary>All stored products, flattened across batches.</summary>
    public IReadOnlyList<MerchantProduct> Products => _batches.SelectMany(b => b).ToList();

    public Task InsertBatchAsync(IReadOnlyCollection<MerchantProduct> products, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(products);

        // Copy defensively: the ingestion loop reuses its buffer between
        // batches, so storing the caller's collection would let a later Clear()
        // silently empty what we already "persisted".
        _batches.Add(products.ToList());
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<MerchantProduct>> GetByMerchantIdAsync(
        int merchantId, int limit = 1000, CancellationToken ct = default)
    {
        IReadOnlyList<MerchantProduct> matches = Products
            .Where(p => p.MerchantId == merchantId)
            .Take(limit)
            .ToList();

        return Task.FromResult(matches);
    }

    public async IAsyncEnumerable<IReadOnlyList<MerchantProduct>> StreamByMerchantAsync(
        int merchantId, int batchSize,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        var matches = Products.Where(p => p.MerchantId == merchantId).ToList();

        for (var offset = 0; offset < matches.Count; offset += batchSize)
        {
            ct.ThrowIfCancellationRequested();
            yield return matches.Skip(offset).Take(batchSize).ToList();
        }

        await Task.CompletedTask;
    }

    public Task<WatermarkPage<MerchantProduct>> GetIngestedAfterAsync(
        Watermark cursor, int batchSize, CancellationToken ct = default) =>
        throw new NotSupportedException("The ingestion watermark scan is outside the walking skeleton's scope.");

    public Task<WatermarkPage<MerchantProduct>> GetCorrelatedAfterAsync(
        Watermark cursor, int batchSize, CancellationToken ct = default) =>
        throw new NotSupportedException("The correlation watermark scan is outside the walking skeleton's scope.");
}
