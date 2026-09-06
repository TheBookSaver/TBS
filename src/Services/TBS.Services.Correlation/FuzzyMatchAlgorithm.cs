using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models;
using TBS.DataModel.Models.Product;
using TBS.DataModel.Settings;
using FuzzySharp;
using Microsoft.Extensions.Logging;

namespace TBS.Services.Correlation;

/// <summary>
/// Fuzzy scoring algorithm for listings not resolved by BarcodeExact.
/// Scores each listing against candidate CoreProducts (narrowed by brand/product_type)
/// and decides AutoCorrelate / Queue / CreateNew based on CorrelationSettings thresholds.
/// Candidates are fetched in parallel up to the configured concurrency limit.
/// </summary>
public class FuzzyMatchAlgorithm(
    ICoreProductRepository coreProductRepository,
    ILogger<FuzzyMatchAlgorithm> logger) : ICorrelationAlgorithm
{
    public string Name => "FuzzyMatch";

    public async Task<IReadOnlyList<CorrelationDecision>> DecideBatchAsync(
        IReadOnlyList<MerchantProductListing> listings,
        CorrelationAlgorithmSettings settings,
        CorrelationSettings thresholds,
        CancellationToken ct)
    {
        var decisions = new CorrelationDecision[listings.Count];
        using var semaphore = new SemaphoreSlim(settings.Concurrency, settings.Concurrency);

        var tasks = listings.Select(async (listing, index) =>
        {
            await semaphore.WaitAsync(ct);
            try
            {
                decisions[index] = await DecideSingleAsync(listing, settings, thresholds, ct);
            }
            finally
            {
                semaphore.Release();
            }
        });

        await Task.WhenAll(tasks);
        return decisions;
    }

    private async Task<CorrelationDecision> DecideSingleAsync(
        MerchantProductListing listing,
        CorrelationAlgorithmSettings settings,
        CorrelationSettings thresholds,
        CancellationToken ct)
    {
        var candidates = await coreProductRepository.GetCandidatesAsync(
            listing.Brand, listing.ProductType, settings.MaxCandidates, ct);

        // Guard: a listing with a valid barcode must never be fuzzy-matched to a CoreProduct
        // that has a different non-empty barcode. Different valid ISBNs = different products,
        // regardless of how similar the title/brand looks.
        var listingHasValidBarcode = !string.IsNullOrWhiteSpace(listing.Gtin)
            && (TBS.Common.BarcodeUtils.Barcode13.IsValid(listing.Gtin)
             || TBS.Common.BarcodeUtils.Barcode10.IsValid(listing.Gtin));

        CoreProduct? best = null;
        var bestScore   = 0.0;
        var secondScore = 0.0; // second-best score for ambiguity detection

        foreach (var candidate in candidates)
        {
            // Skip candidates that have a different known barcode — definitively a different product.
            if (listingHasValidBarcode
                && !string.IsNullOrWhiteSpace(candidate.Barcode)
                && candidate.Barcode != listing.Gtin)
                continue;

            var score = CalculateScore(listing, candidate, settings);
            if (score > bestScore)
            {
                secondScore = bestScore; // previous best becomes second
                bestScore   = score;
                best        = candidate;
            }
            else if (score > secondScore)
            {
                secondScore = score;
            }
        }

        if (best is null || bestScore < thresholds.NewCoreProductThreshold)
        {
            logger.LogDebug("Listing {Id}: fuzzy found no adequate match (best={Score:F2}) → CreateNew", listing.Id, bestScore);
            return new CorrelationDecision(listing.Id, CorrelationDecisionType.CreateNew, null, bestScore, Name);
        }

        // Ambiguity check: if the second-best candidate also scores above the auto-correlate
        // threshold minus the ambiguity delta, both are plausible matches and an operator must decide.
        var ambiguityThreshold = thresholds.CorrelationAutoThreshold - settings.AmbiguityDelta;
        if (bestScore >= thresholds.CorrelationAutoThreshold && secondScore >= ambiguityThreshold)
        {
            logger.LogDebug(
                "Listing {Id}: ambiguous match (best={Best:F2}, second={Second:F2}, threshold={Threshold:F2}) → Queue",
                listing.Id, bestScore, secondScore, ambiguityThreshold);
            return new CorrelationDecision(listing.Id, CorrelationDecisionType.Queue, best.Id, bestScore, Name);
        }

        if (bestScore >= thresholds.CorrelationAutoThreshold)
        {
            logger.LogDebug("Listing {Id}: fuzzy auto-correlated → CoreProduct {CoreId} (score={Score:F2})", listing.Id, best.Id, bestScore);
            return new CorrelationDecision(listing.Id, CorrelationDecisionType.AutoCorrelate, best.Id, bestScore, Name);
        }

        logger.LogDebug("Listing {Id}: fuzzy queued for operator (score={Score:F2}, CoreProduct {CoreId})", listing.Id, bestScore, best.Id);
        return new CorrelationDecision(listing.Id, CorrelationDecisionType.Queue, best.Id, bestScore, Name);
    }

    private double CalculateScore(
        MerchantProductListing listing,
        CoreProduct core,
        CorrelationAlgorithmSettings s)
    {
        double nameScore = Fuzz.TokenSetRatio(
            listing.Title.ToLowerInvariant(),
            core.Name.ToLowerInvariant()) / 100.0;

        double brandScore = string.IsNullOrEmpty(listing.Brand) || string.IsNullOrEmpty(core.Brand)
            ? 0.5
            : Fuzz.Ratio(listing.Brand.ToLowerInvariant(), core.Brand.ToLowerInvariant()) / 100.0;

        double categoryScore = string.Equals(listing.ProductType, core.Category, StringComparison.OrdinalIgnoreCase)
            ? 1.0 : 0.0;

        return (nameScore * s.NameWeight) + (brandScore * s.BrandWeight) + (categoryScore * s.CategoryWeight);
    }
}
