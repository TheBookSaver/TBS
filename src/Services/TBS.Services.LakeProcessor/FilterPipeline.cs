using TBS.Common.BarcodeUtils;
using TBS.DataModel;
using TBS.DataModel.Models;
using TBS.DataModel.Models.Product;
using TBS.DataModel.Models.Rules;

namespace TBS.Services.LakeProcessor;

/// <summary>
/// Evaluates whether a merchant product should be promoted from ClickHouse A to PostgreSQL.
/// All rules are data-driven - loaded as dynamic PromotionRule rows from PostgreSQL (general
/// rules + rules assigned to the product's merchant/feed), resolved by the caller via
/// IPromotionRuleResolver before calling this method. Every applicable rule must pass (AND).
/// </summary>
public class FilterPipeline
{
    /// <summary>
    /// Returns Result.Ok(product) if all applicable rules pass, Result.Fail(reason) on the first
    /// rule that rejects it. Bypass rule: products already correlated to a CoreProduct skip all
    /// rule evaluation.
    /// </summary>
    public Result<MerchantProduct> Evaluate(MerchantProduct product, bool isAlreadyCoreProduct, IReadOnlyCollection<PromotionRule> rules)
    {
        if (isAlreadyCoreProduct)
            return Result<MerchantProduct>.Ok(product); // Bypass all rules

        foreach (var rule in rules)
        {
            if (!Evaluate(product, rule, out var reason))
                return Result<MerchantProduct>.Fail(reason);
        }

        return Result<MerchantProduct>.Ok(product);
    }

    private static bool Evaluate(MerchantProduct product, PromotionRule rule, out string reason)
    {
        switch (rule.Kind)
        {
            case RuleKind.HasTitle:
            {
                var hasTitle = !string.IsNullOrWhiteSpace(product.Title);
                if (hasTitle == rule.Include)
                {
                    reason = string.Empty;
                    return true;
                }

                reason = $"Rule '{rule.Name}': product {(rule.Include ? "must" : "must not")} have a title";
                return false;
            }

            case RuleKind.HasBarcode:
            {
                var hasBarcode = !string.IsNullOrWhiteSpace(product.Gtin);
                if (hasBarcode == rule.Include)
                {
                    reason = string.Empty;
                    return true;
                }

                reason = $"Rule '{rule.Name}': product {(rule.Include ? "must" : "must not")} have a barcode";
                return false;
            }

            case RuleKind.HasBookBarcode:
            {
                var isBookBarcode = Barcode13.IsBook(product.Gtin) || Barcode10.IsBook(product.Gtin);
                if (isBookBarcode == rule.Include)
                {
                    reason = string.Empty;
                    return true;
                }

                reason = $"Rule '{rule.Name}': product {(rule.Include ? "must" : "must not")} have a book barcode";
                return false;
            }

            case RuleKind.MaxSellRank:
            {
                var maxSellRank = rule.NumericValue ?? int.MaxValue;
                if (product.SellRank <= maxSellRank)
                {
                    reason = string.Empty;
                    return true;
                }

                reason = $"Rule '{rule.Name}': SellRank {product.SellRank} > max {maxSellRank}";
                return false;
            }

            case RuleKind.MinPrice:
            {
                var minPrice = rule.NumericValue ?? 0;
                if (product.Price > minPrice)
                {
                    reason = string.Empty;
                    return true;
                }

                reason = $"Rule '{rule.Name}': Price {product.Price} must be greater than {minPrice}";
                return false;
            }

            case RuleKind.AllowedCategory:
            {
                var matches = string.Equals(product.GoogleProductCategory, rule.TextValue, StringComparison.OrdinalIgnoreCase);
                if (matches == rule.Include)
                {
                    reason = string.Empty;
                    return true;
                }

                reason = $"Rule '{rule.Name}': category '{product.GoogleProductCategory}' {(rule.Include ? "must" : "must not")} equal '{rule.TextValue}'";
                return false;
            }

            case RuleKind.AllowedProductType:
            {
                var matches = string.Equals(product.ProductType, rule.TextValue, StringComparison.OrdinalIgnoreCase);
                if (matches == rule.Include)
                {
                    reason = string.Empty;
                    return true;
                }

                reason = $"Rule '{rule.Name}': product type '{product.ProductType}' {(rule.Include ? "must" : "must not")} equal '{rule.TextValue}'";
                return false;
            }

            case RuleKind.AllowedCondition:
            {
                // Null/empty condition is treated as a pass — we only reject explicit mismatches.
                if (string.IsNullOrWhiteSpace(product.Condition))
                {
                    reason = string.Empty;
                    return true;
                }

                var matches = string.Equals(product.Condition, rule.TextValue, StringComparison.OrdinalIgnoreCase);
                if (matches == rule.Include)
                {
                    reason = string.Empty;
                    return true;
                }

                reason = $"Rule '{rule.Name}': condition '{product.Condition}' {(rule.Include ? "must" : "must not")} equal '{rule.TextValue}'";
                return false;
            }

            case RuleKind.AllowedAvailability:
            {
                // Null/empty availability is treated as a pass — we only reject explicit mismatches.
                if (string.IsNullOrWhiteSpace(product.Availability))
                {
                    reason = string.Empty;
                    return true;
                }

                var matches = string.Equals(product.Availability, rule.TextValue, StringComparison.OrdinalIgnoreCase);
                if (matches == rule.Include)
                {
                    reason = string.Empty;
                    return true;
                }

                reason = $"Rule '{rule.Name}': availability '{product.Availability}' {(rule.Include ? "must" : "must not")} equal '{rule.TextValue}'";
                return false;
            }

            default:
                reason = string.Empty;
                return true;
        }
    }
}

