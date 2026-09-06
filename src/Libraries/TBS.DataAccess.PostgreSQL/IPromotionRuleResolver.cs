using TBS.DataModel.Models.Rules;

namespace TBS.DataAccess.PostgreSQL
{
    public interface IPromotionRuleResolver
    {
        /// <summary>
        /// Resolves the full set of active promotion rules applicable to a given merchant/feed:
        /// general rules (no assignments) + rules assigned to the merchant + rules assigned to
        /// the feed, deduplicated by rule id. All returned rules must pass (AND) for a product to
        /// be promoted (see TBS.Services.LakeProcessor.FilterPipeline).
        /// </summary>
        Task<List<PromotionRule>> ResolveAsync(int merchantId, int? merchantFeedId, CancellationToken ct = default);
    }
}
