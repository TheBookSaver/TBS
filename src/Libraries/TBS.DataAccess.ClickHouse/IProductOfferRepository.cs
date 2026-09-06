namespace TBS.DataAccess.ClickHouse;

/// <summary>A merchant's current offer on a product, for the product page.</summary>
/// <param name="MerchantId">Merchant offering the book.</param>
/// <param name="ExternalId">Merchant's own product id, needed to build the outbound link.</param>
/// <param name="MerchantUrl">Destination URL from the feed.</param>
/// <param name="Price">Latest recorded price.</param>
/// <param name="Currency">
/// ISO 4217 code as recorded. Empty when the feed did not state one â€” callers
/// must treat that as unknown rather than guessing, because rendering an
/// unpriced-in-unknown-currency offer as though it were local currency is a
/// silent, plausible-looking error.
/// </param>
/// <param name="RecordedAt">When the price was observed, for a freshness indicator.</param>
public sealed record ProductOffer(
    int MerchantId,
    string ExternalId,
    string MerchantUrl,
    decimal Price,
    string Currency,
    DateTime RecordedAt);

/// <summary>
/// Read access to current offers, for the product detail page.
///
/// Separate from <see cref="IClickEventRepository"/>, which is about recording
/// outbound clicks and resolving a single offer at redirect time. This is a
/// user-facing read path with different callers and different latency needs.
/// </summary>
public interface IProductOfferRepository
{
    /// <summary>
    /// Latest offer from every merchant carrying the product, cheapest first.
    /// Empty when nobody currently lists it.
    /// </summary>
    Task<IReadOnlyList<ProductOffer>> GetOffersAsync(
        long coreProductId, CancellationToken ct = default);
}
