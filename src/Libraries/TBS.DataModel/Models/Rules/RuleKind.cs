namespace TBS.DataModel.Models.Rules;

/// <summary>
/// The kind of condition a <see cref="PromotionRule"/> evaluates against a raw ClickHouse
/// MerchantProduct, prior to promotion into the curated PostgreSQL merchant_products table.
/// Only pre-correlation fields may be used (no CorrelationStatus/CoreProductId).
/// </summary>
public enum RuleKind
{
    /// <summary>Product must (or must not, depending on Include) have a non-empty Gtin/barcode.</summary>
    HasBarcode,

    /// <summary>Product must (or must not) have a Gtin that is a valid book barcode (ISBN-10/13).</summary>
    HasBookBarcode,

    /// <summary>
    /// Product must (or must not) have a non-empty, non-whitespace title.
    /// Note: an empty title check is also enforced unconditionally as a built-in guard
    /// in FilterPipeline regardless of whether this rule is assigned.
    /// </summary>
    HasTitle,

    /// <summary>Product's SellRank must be less than or equal to NumericValue. Include is not used.</summary>
    MaxSellRank,

    /// <summary>
    /// Product's Price must be greater than NumericValue (default 0).
    /// A price of zero almost always indicates a feed error. Include is not used.
    /// </summary>
    MinPrice,

    /// <summary>Product's GoogleProductCategory must (or must not) equal TextValue.</summary>
    AllowedCategory,

    /// <summary>Product's ProductType must (or must not) equal TextValue.</summary>
    AllowedProductType,

    /// <summary>
    /// Product's Condition must (or must not) equal TextValue (e.g. "new", "used", "refurbished").
    /// Null/empty condition passes this rule â€” only explicit non-matching values are rejected.
    /// </summary>
    AllowedCondition,

    /// <summary>
    /// Product's Availability must (or must not) equal TextValue (e.g. "in stock", "out of stock").
    /// Null/empty availability passes this rule â€” only explicit non-matching values are rejected.
    /// Enable with caution: only if the feed reliably populates this field.
    /// </summary>
    AllowedAvailability,
}
