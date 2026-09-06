using TBS.DataModel.Models.Product;
using TBS.DataModel.Settings;

namespace TBS.DataModel.Models;

/// <summary>
/// The outcome of one correlation algorithm for a single listing.
/// Type = null means the algorithm could not resolve this listing â€” it will be passed
/// to the next algorithm in the pipeline.
/// </summary>
public record CorrelationDecision(
    long                   ListingId,
    CorrelationDecisionType? Type,        // null = unresolved
    int?                   CoreProductId,
    double                 Score,
    string                 AlgorithmName
);

/// <summary>
/// Contract for a correlation algorithm. Each implementation processes a batch of listings
/// and returns one decision per listing. Unresolved listings (Type = null) flow to the
/// next algorithm in the pipeline.
/// </summary>
public interface ICorrelationAlgorithm
{
    string Name { get; }

    Task<IReadOnlyList<CorrelationDecision>> DecideBatchAsync(
        IReadOnlyList<MerchantProductListing> listings,
        CorrelationAlgorithmSettings settings,
        CorrelationSettings thresholds,
        CancellationToken ct);
}
