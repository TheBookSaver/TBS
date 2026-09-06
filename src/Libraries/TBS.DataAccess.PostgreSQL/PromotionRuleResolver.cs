using TBS.DataModel.Models.Rules;

namespace TBS.DataAccess.PostgreSQL;

/// <summary>
/// Combines general (unassigned) promotion rules with rules explicitly assigned to a merchant
/// and/or merchant feed, deduplicated by rule id.
/// </summary>
public class PromotionRuleResolver(IPromotionRuleRepository repository) : IPromotionRuleResolver
{
    public async Task<List<PromotionRule>> ResolveAsync(int merchantId, int? merchantFeedId, CancellationToken ct = default)
    {
        var general = await repository.GetGeneralRulesAsync(ct);
        var merchantRules = await repository.GetByMerchantIdAsync(merchantId, ct);

        var feedRules = merchantFeedId is not null
            ? await repository.GetByMerchantFeedIdAsync(merchantFeedId.Value, ct)
            : [];

        var combined = new Dictionary<int, PromotionRule>();
        foreach (var rule in general.Concat(merchantRules).Concat(feedRules))
        {
            combined[rule.Id] = rule;
        }

        return combined.Values.ToList();
    }
}
