using TBS.Common.BarcodeUtils;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models;
using TBS.DataModel.Models.Product;
using TBS.DataModel.Settings;
using FuzzySharp;
using Microsoft.Extensions.Logging;

namespace TBS.Services.Correlation;

/// <summary>
/// Batch barcode (ISBN-10/13) exact-match algorithm.
///
/// For each batch:
///   1. Filter to listings with a structurally valid GTIN.
///   2. Single batch SQL: SELECT * FROM core_products WHERE barcode = ANY(@barcodes)
///   3. For each match, validate name similarity >= min_name_confidence.
///      - Pass: AutoCorrelate.
///      - Fail (barcode conflict, name too different): apply barcode_conflict_action.
///   4. Listings with no barcode or no DB match → Type = null (passed to next algorithm).
/// </summary>
public class BarcodeExactAlgorithm(
    ICoreProductRepository coreProductRepository,
    ILogger<BarcodeExactAlgorithm> logger) : ICorrelationAlgorithm
{
    public string Name => "BarcodeExact";

    public async Task<IReadOnlyList<CorrelationDecision>> DecideBatchAsync(
        IReadOnlyList<MerchantProductListing> listings,
        CorrelationAlgorithmSettings settings,
        CorrelationSettings thresholds,
        CancellationToken ct)
    {
        var decisions = new List<CorrelationDecision>(listings.Count);

        // Collect valid GTINs from this batch
        var validGtins = listings
            .Where(l => !string.IsNullOrWhiteSpace(l.Gtin)
                     && (Barcode13.IsValid(l.Gtin) || Barcode10.IsValid(l.Gtin)))
            .Select(l => l.Gtin!)
            .Distinct()
            .ToList();

        if (validGtins.Count == 0)
        {
            // No valid barcodes in this batch — all unresolved
            decisions.AddRange(listings.Select(l => Unresolved(l.Id)));
            return decisions;
        }

        // Single batch lookup for all unique GTINs
        var coreByBarcode = await coreProductRepository.GetByBarcodesAsync(validGtins, ct);

        foreach (var listing in listings)
        {
            var isValidGtin = !string.IsNullOrWhiteSpace(listing.Gtin)
                && (Barcode13.IsValid(listing.Gtin) || Barcode10.IsValid(listing.Gtin));

            if (!isValidGtin)
            {
                decisions.Add(Unresolved(listing.Id));
                continue;
            }

            if (!coreByBarcode.TryGetValue(listing.Gtin!, out var core))
            {
                // No existing CoreProduct with this barcode → unresolved (will CreateNew later)
                decisions.Add(Unresolved(listing.Id));
                continue;
            }

            // Found a barcode match — validate name similarity
            var nameScore = Fuzz.TokenSetRatio(
                listing.Title.ToLowerInvariant(),
                core.Name.ToLowerInvariant()) / 100.0;

            if (nameScore >= settings.MinNameConfidence)
            {
                // Good match — AutoCorrelate
                var score = 0.70 + (nameScore * 0.30);
                decisions.Add(new CorrelationDecision(listing.Id, CorrelationDecisionType.AutoCorrelate, core.Id, score, Name));
                logger.LogDebug(
                    "Listing {Id}: barcode {Gtin} matched CoreProduct {CoreId} (nameScore={Score:F2})",
                    listing.Id, listing.Gtin, core.Id, nameScore);
            }
            else
            {
                // Barcode matches but name is too different — dirty data
                logger.LogDebug(
                    "Listing {Id}: barcode {Gtin} matched CoreProduct {CoreId} but name similarity too low ({Score:F2}) — conflict action: {Action}",
                    listing.Id, listing.Gtin, core.Id, nameScore, settings.BarcodeConflictAction);

                decisions.Add(settings.BarcodeConflictAction switch
                {
                    "TrustBarcode"  => new CorrelationDecision(listing.Id, CorrelationDecisionType.AutoCorrelate, core.Id, 0.70, Name),
                    "FuzzyFallback" => Unresolved(listing.Id),   // let FuzzyMatch decide
                    _               => new CorrelationDecision(listing.Id, CorrelationDecisionType.Queue, core.Id, nameScore, Name),
                });
            }
        }

        return decisions;
    }

    private static CorrelationDecision Unresolved(long listingId) =>
        new(listingId, null, null, 0.0, "BarcodeExact");
}
