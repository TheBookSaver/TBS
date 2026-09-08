using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models.Merchant;
using Microsoft.Extensions.Caching.Memory;

namespace TBS.Web.Api.Services;

/// <summary>
/// Cached lookup of merchant display data and shipping regions.
///
/// Every product page needs a name, logo and region list for each offering
/// merchant. Without caching that is one PostgreSQL round trip per product view
/// for data that changes perhaps weekly, on the hottest path on the site. The
/// whole merchant set is small enough to hold in memory, so it is loaded once
/// and refreshed on a short interval.
/// </summary>
public sealed class MerchantDirectory(
    IMerchantRepository merchants,
    IMemoryCache cache,
    ILogger<MerchantDirectory> logger)
{
    private const string CacheKey = "tbs:merchants";
    private const string LastGoodKey = "tbs:merchants:last-good";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

    public async Task<IReadOnlyDictionary<int, Merchant>> GetAllAsync(CancellationToken ct = default)
    {
        if (cache.TryGetValue(CacheKey, out IReadOnlyDictionary<int, Merchant>? cached) && cached is not null)
            return cached;

        try
        {
            // GetAllAsync, not GetActiveAsync. "Active" there means the
            // merchant has an active *ingestion feed*, which is a pipeline
            // concern: a merchant whose feed is paused still has valid offers
            // already collected, and hiding them would blank out the price
            // comparison for reasons the visitor cannot see.
            //
            // PublishingActive is the flag that actually governs whether a
            // merchant should appear on the site.
            var all = await merchants.GetAllAsync(ct);

            var map = all
                .Where(m => m.PublishingActive)
                .ToDictionary(m => m.Id);

            cache.Set(CacheKey, (IReadOnlyDictionary<int, Merchant>)map, CacheDuration);

            // Retained without expiry as the fallback for a failed refresh. The
            // merchant set is small and bounded, so holding a second copy costs
            // nothing next to the alternative below.
            cache.Set(LastGoodKey, (IReadOnlyDictionary<int, Merchant>)map,
                new MemoryCacheEntryOptions { Priority = CacheItemPriority.NeverRemove });

            return map;
        }
        catch (Exception ex)
        {
            // Serve the last good copy rather than an empty map. An empty map is
            // not merely degraded: OutController treats a merchant missing from
            // this dictionary as unknown and returns NotFound, so every affiliate
            // redirect 404s until the next successful refresh. Merchant data
            // changes weekly, so a stale copy is very nearly correct, while an
            // empty one stops the site earning.
            if (cache.TryGetValue(LastGoodKey, out IReadOnlyDictionary<int, Merchant>? lastGood) &&
                lastGood is not null)
            {
                logger.LogWarning(ex,
                    "Merchant directory refresh failed; serving {Count} merchants from the last good copy.",
                    lastGood.Count);
                return lastGood;
            }

            // No previous success to fall back on — only reachable if the very
            // first load fails. Offers render without merchant names and every
            // redirect 404s, so this is an error, not a degradation.
            logger.LogError(ex,
                "Merchant directory load failed with no previous copy available. " +
                "Offer links will return NotFound until a load succeeds.");
            return new Dictionary<int, Merchant>();
        }
    }

    /// <summary>
    /// Whether a merchant ships to a country.
    ///
    /// Tri-state, and the null case carries most of the weight. Null means
    /// "cannot be determined" — either no region is known for the visitor
    /// (the normal situation for a crawler) or the merchant has declared no
    /// restrictions. Both must render as a visible offer.
    ///
    /// Collapsing null to false would produce a page showing no purchasable
    /// offers to Googlebot, and that empty render is the one that gets indexed.
    /// </summary>
    public static bool? ShipsTo(Merchant merchant, string? countryCode)
    {
        if (string.IsNullOrWhiteSpace(countryCode)) return null;
        if (merchant.Countries.Length == 0) return null;

        return merchant.Countries.Any(c =>
            string.Equals(c, countryCode, StringComparison.OrdinalIgnoreCase));
    }
}
