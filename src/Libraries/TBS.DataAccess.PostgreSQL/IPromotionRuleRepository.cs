using TBS.DataModel.Models.Rules;

namespace TBS.DataAccess.PostgreSQL
{
    public interface IPromotionRuleRepository
    {
        Task<List<PromotionRule>> GetAllAsync(CancellationToken ct = default);

        Task<PromotionRule?> GetByIdAsync(int id, CancellationToken ct = default);

        /// <summary>Rules with no rows in either assignment table - apply to every merchant/feed.</summary>
        Task<List<PromotionRule>> GetGeneralRulesAsync(CancellationToken ct = default);

        Task<List<PromotionRule>> GetByMerchantIdAsync(int merchantId, CancellationToken ct = default);

        Task<List<PromotionRule>> GetByMerchantFeedIdAsync(int merchantFeedId, CancellationToken ct = default);

        Task<int> InsertAsync(PromotionRule rule, CancellationToken ct = default);

        Task UpdateAsync(PromotionRule rule, CancellationToken ct = default);

        Task DeleteAsync(int id, CancellationToken ct = default);

        Task AssignToMerchantAsync(int ruleId, int merchantId, CancellationToken ct = default);

        Task UnassignFromMerchantAsync(int ruleId, int merchantId, CancellationToken ct = default);

        Task AssignToMerchantFeedAsync(int ruleId, int merchantFeedId, CancellationToken ct = default);

        Task UnassignFromMerchantFeedAsync(int ruleId, int merchantFeedId, CancellationToken ct = default);

        /// <summary>Returns the set of merchant ids currently assigned to the given rule.</summary>
        Task<HashSet<int>> GetByMerchantIdAssignmentsAsync(int ruleId, CancellationToken ct = default);

        /// <summary>Returns the set of merchant feed ids currently assigned to the given rule.</summary>
        Task<HashSet<int>> GetByFeedIdAssignmentsAsync(int ruleId, CancellationToken ct = default);
    }
}
