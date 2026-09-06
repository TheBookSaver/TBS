using System;

namespace TBS.DataModel.Models.Product;

/// <summary>
/// A single product record as ingested from a merchant's feed, prior to correlation/normalization
/// into the core book catalog. Column set is derived from the Google Merchant Center product feed
/// specification (the fields our XML/CSV/JSON feed schemas map into).
/// </summary>
public class MerchantProduct
{
    public long     Id                     { get; set; }
    public int      MerchantId             { get; set; }

    /// <summary>Merchant's own item id (feed: id).</summary>
    public string   ExternalId             { get; set; } = string.Empty;

    public string   Title                  { get; set; } = string.Empty;
    public string?  Description            { get; set; }
    public string?  Link                   { get; set; }
    public string?  ImageLink              { get; set; }

    /// <summary>in stock / out of stock / preorder / backorder (feed: availability).</summary>
    public string?  Availability           { get; set; }

    public decimal  Price                  { get; set; }
    public string   Currency               { get; set; } = "GBP";
    public decimal? SalePrice              { get; set; }

    /// <summary>Global Trade Item Number - for books, the ISBN-13/EAN (feed: gtin).</summary>
    public string?  Gtin                   { get; set; }

    /// <summary>Manufacturer Part Number - sometimes ISBN-10 or a merchant SKU (feed: mpn).</summary>
    public string?  Mpn                    { get; set; }

    /// <summary>Feed: brand. For books this is often (imperfectly) the publisher.</summary>
    public string?  Brand                  { get; set; }

    /// <summary>new / refurbished / used (feed: condition).</summary>
    public string?  Condition              { get; set; }

    /// <summary>Explicit/mature content flag (feed: adult).</summary>
    public bool?    IsAdult                { get; set; }

    /// <summary>Google's own taxonomy, e.g. "Media > Books" (feed: google_product_category).</summary>
    public string?  GoogleProductCategory  { get; set; }

    /// <summary>Merchant's own category breadcrumb (feed: product_type).</summary>
    public string?  ProductType            { get; set; }

    /// <summary>Groups variant listings of the same underlying product (feed: item_group_id).</summary>
    public string?  ItemGroupId            { get; set; }

    /// <summary>
    /// Raw, unparsed product_detail (and similar structured attribute) blob as JSON text.
    /// Preserves data such as Author/Publisher/Translator/Editor that Google's schema has no
    /// dedicated fields for, until the contributor-extraction pipeline processes it.
    /// </summary>
    public string?  ProductDetailJson      { get; set; }

    /// <summary>Computed later by the correlation/ranking pipeline; not populated by feed parsing.</summary>
    public int      SellRank               { get; set; }

    /// <summary>
    /// Sub-merchant/seller name from the feed, when the feed provides one (Shape A/B feeds).
    /// Null for feeds that only list the merchant itself as the seller.
    /// </summary>
    public string?  SellerName             { get; set; }

    /// <summary>Computed later by the correlation pipeline; not populated by feed parsing.</summary>
    public int      SubMerchantCount       { get; set; }

    /// <summary>
    /// Set when this product has a matching row in The Book Saver.product_core_mapping (ClickHouse A).
    /// Populated only by the JOIN queries in MerchantProductRepository watermark scans.
    /// 0 means not yet correlated.
    /// </summary>
    public long     CoreProductId          { get; set; }

    public DateTime IngestedAt             { get; set; }
}
