using TBS.DataModel.Models.Product;

namespace TBS.Services.LakeProcessor;

/// <summary>
/// Maps a raw ClickHouse MerchantProduct (per-feed-cycle snapshot) into a MerchantProductListing
/// candidate for promotion to PostgreSQL. Correlation/is_active fields are intentionally left at
/// their defaults here — FilterPipeline/the promotion repository never touch them for existing rows.
/// seller_name falls back to merchantName when the feed provides no dedicated seller field, so
/// operators always see a non-null seller on new listings.
/// </summary>
public static class MerchantProductListingMapper
{
    public static MerchantProductListing ToListing(MerchantProduct product, string merchantName) => new()
    {
        MerchantId             = product.MerchantId,
        ExternalId             = product.ExternalId,
        Title                  = product.Title,
        Availability           = product.Availability,
        Price                  = product.Price,
        Currency               = product.Currency,
        SalePrice              = product.SalePrice,
        Description            = product.Description,
        Link                   = product.Link,
        ImageLink              = product.ImageLink,
        Gtin                   = product.Gtin,
        Mpn                    = product.Mpn,
        Brand                  = product.Brand,
        Condition              = product.Condition,
        IsAdult                = product.IsAdult,
        GoogleProductCategory  = product.GoogleProductCategory,
        ProductType            = product.ProductType,
        ItemGroupId            = product.ItemGroupId,
        ProductDetailJson      = string.IsNullOrWhiteSpace(product.ProductDetailJson) ? "{}" : product.ProductDetailJson,
        SellRank               = product.SellRank,
        // Seller data: use feed's own seller name if available, fall back to the merchant name.
        // SellerPrice uses the product price at promotion time as the initial reference.
        // Both are stamp-once — the repository COALESCE keeps the first-seen value forever.
        SellerName             = product.SellerName ?? merchantName,
        SellerPrice            = product.Price,
        LastSeenAt             = DateTime.UtcNow,
    };
}
