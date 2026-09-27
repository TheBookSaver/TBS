using TBS.DataModel.Models.Product;
using TBS.Web.Contracts;
using TBS.Web.Contracts.Products;
using TBS.Web.Contracts.Search;

namespace TBS.EndToEnd.Tests.Fakes;

/// <summary>
/// Projects ingested <see cref="MerchantProduct"/> rows into the
/// TBS.Web.Contracts DTOs that TBS.Web.Site renders.
///
/// In production this journey runs through correlation into a CoreProduct,
/// Elasticsearch indexing and the TBS.Web.Api controllers. This projection
/// stands in for that middle so the walking skeleton can assert that a product
/// read from a feed is expressible as the contract the frontend consumes —
/// prices, ISBN, cover URL and offer path all present and correctly shaped.
///
/// It is a stand-in, not a reimplementation: it asserts the shape of the
/// contract, not the behaviour of the controllers.
/// </summary>
internal static class StorefrontProjection
{
    /// <summary>
    /// Builds the cover URL for a book.
    ///
    /// Deliberately extensionless. Per ADR-0028 the stored variants (JPEG, and
    /// WebP later) are selected by nginx through Accept-header content
    /// negotiation, so naming ".jpg" here would pin every visitor to one format
    /// and defeat the negotiation entirely.
    ///
    /// Keyed on the core product id to match TBS.Web.Api's CoverUrlBuilder and the
    /// storage layout, which shards on that id. The variant is explicit in the path because
    /// Accept negotiation selects format, not size. Emitted unconditionally: whether a cover
    /// was actually acquired is resolved by nginx against the filesystem.
    /// </summary>
    public static string? CoverUrl(MerchantProduct product, int coreProductId, string variant) =>
        coreProductId > 0 ? $"/covers/{coreProductId:x8}/{variant}" : null;

    /// <summary>
    /// The affiliate redirect path. Contains no click id: per ADR-0012 the id
    /// is minted inside the redirect, so the rendered response stays identical
    /// for every visitor and remains cacheable.
    /// </summary>
    public static string OutPath(int coreProductId, int merchantId) =>
        $"/out/{coreProductId}/{merchantId}";

    /// <summary>
    /// The price a visitor acts on: the sale price when the merchant is running
    /// one, otherwise the list price. The merchant's own currency is carried
    /// through untouched, per ADR-0007.
    /// </summary>
    public static PriceDto EffectivePrice(MerchantProduct product) =>
        new(product.SalePrice ?? product.Price, product.Currency);

    public static SearchResultItem ToSearchResultItem(MerchantProduct product, int coreProductId, string slug) =>
        new(
            Id: coreProductId,
            Slug: slug,
            Title: product.Title,
            Author: AuthorFrom(product) ?? string.Empty,
            ImageUrl: CoverUrl(product, coreProductId, "card"),
            FromPrice: EffectivePrice(product),
            PriceDropped: product.SalePrice is not null && product.SalePrice < product.Price,
            OfferCount: 1);

    public static OfferDto ToOffer(MerchantProduct product, int coreProductId, string merchantName) =>
        new(
            MerchantId: product.MerchantId,
            MerchantName: merchantName,
            MerchantLogoUrl: null,
            Price: EffectivePrice(product),
            Availability: product.Availability,
            Condition: product.Condition,
            ShipsToCountries: [],
            OutPath: OutPath(coreProductId, product.MerchantId));

    public static ProductDetailResponse ToProductDetail(
        MerchantProduct product, int coreProductId, string slug, string merchantName)
    {
        var offer = ToOffer(product, coreProductId, merchantName);

        return new ProductDetailResponse(
            Id: coreProductId,
            Slug: slug,
            CanonicalPath: $"/book/{slug}-{coreProductId}",
            Title: product.Title,
            Author: AuthorFrom(product) ?? string.Empty,
            Publisher: PublisherFrom(product) ?? product.Brand,
            Isbn: product.Gtin,
            Description: product.Description,
            ImageUrl: CoverUrl(product, coreProductId, "detail"),
            Category: product.ProductType,
            Offers: [offer],
            Aggregate: new AggregateOfferDto(
                LowPrice: offer.Price.Amount,
                HighPrice: offer.Price.Amount,
                PriceCurrency: offer.Price.Currency,
                OfferCount: 1),
            InWishlist: false);
    }

    /// <summary>
    /// Author and publisher have no Google Shopping field of their own, so they
    /// are recovered from the flattened g:product_detail blob.
    /// </summary>
    public static string? AuthorFrom(MerchantProduct product) => DetailValue(product, "Author");

    public static string? PublisherFrom(MerchantProduct product) => DetailValue(product, "Publisher");

    private static string? DetailValue(MerchantProduct product, string key)
    {
        if (string.IsNullOrWhiteSpace(product.ProductDetailJson))
            return null;

        using var document = System.Text.Json.JsonDocument.Parse(product.ProductDetailJson);
        return document.RootElement.TryGetProperty(key, out var value) ? value.GetString() : null;
    }
}
