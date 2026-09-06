namespace TBS.DataModel.Models.Rules;

/// <summary>
/// A single, atomic product-selection rule used by TBS.Services.LakeProcessor's promotion pipeline to decide
/// whether a raw ClickHouse MerchantProduct should be promoted into the curated PostgreSQL
/// merchant_products table.
///
/// Rules are assigned to merchants and/or merchant feeds via
/// promotion_rule_merchant_assignments / promotion_rule_merchant_feed_assignments
/// (many-to-many). A rule with no assignments at all is a "general" rule that applies to every
/// merchant/feed. When evaluating a product, all applicable rules (general + assigned to its
/// merchant + assigned to its feed) must pass (logical AND) for the product to be promoted.
/// </summary>
public class PromotionRule
{
    public int      Id           { get; set; }

    public string   Name         { get; set; } = string.Empty;

    public RuleKind Kind         { get; set; }

    /// <summary>
    /// For include/exclude style kinds (HasBarcode, HasBookBarcode, AllowedCategory,
    /// AllowedProductType): true = product must satisfy the condition to pass, false = product
    /// must NOT satisfy the condition (excluded if it does). Not used by MaxSellRank.
    /// </summary>
    public bool     Include      { get; set; } = true;

    /// <summary>Used by AllowedCategory/AllowedProductType.</summary>
    public string?  TextValue    { get; set; }

    /// <summary>Used by MaxSellRank.</summary>
    public int?     NumericValue { get; set; }

    public bool     IsActive     { get; set; } = true;

    public DateTime CreatedAt    { get; set; }

    public DateTime UpdatedAt    { get; set; }
}
