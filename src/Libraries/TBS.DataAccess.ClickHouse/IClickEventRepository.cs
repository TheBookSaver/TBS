using TBS.DataModel.Models;

namespace TBS.DataAccess.ClickHouse;

/// <summary>A merchant offer as needed by the outbound click redirect.</summary>
/// <param name="MerchantId">Merchant offering the product.</param>
/// <param name="ExternalId">Merchant's own product id.</param>
/// <param name="MerchantUrl">Destination URL as supplied by the feed.</param>
/// <param name="Price">Latest known price.</param>
/// <param name="Currency">Price currency.</param>
public readonly record struct MerchantOffer(
    int     MerchantId,
    string  ExternalId,
    string  MerchantUrl,
    decimal Price,
    string  Currency);

public interface IClickEventRepository
{
    /// <summary>
    /// Records an outbound click. Callers should not await this on the request path â€”
    /// a lost click log is far cheaper than a delayed or failed redirect.
    /// </summary>
    Task InsertAsync(ClickEvent clickEvent, CancellationToken ct = default);

    /// <summary>
    /// Returns the current offer for a given product/merchant pair, or null if that
    /// merchant no longer offers the product.
    /// </summary>
    Task<MerchantOffer?> GetOfferAsync(
        long coreProductId, int merchantId, CancellationToken ct = default);
}
