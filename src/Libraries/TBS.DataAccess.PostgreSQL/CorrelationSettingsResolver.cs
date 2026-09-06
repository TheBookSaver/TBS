using System.Threading;
using System.Threading.Tasks;
using TBS.DataModel.Settings;

namespace TBS.DataAccess.PostgreSQL;

/// <summary>
/// Merges the three correlation-settings tiers (global -&gt; merchant-feed override -&gt; merchant
/// override) into a single effective CorrelationSettings, field by field. Merchant overrides take
/// precedence over feed overrides, which take precedence over the global baseline.
/// </summary>
public class CorrelationSettingsResolver(ICorrelationSettingsRepository repository) : ICorrelationSettingsResolver
{
    public async Task<CorrelationSettings> ResolveAsync(int merchantId, int? merchantFeedId, CancellationToken ct = default)
    {
        var effective = await repository.GetGlobalAsync(ct);

        if (merchantFeedId is not null)
        {
            var feedOverride = await repository.GetByMerchantFeedIdAsync(merchantFeedId.Value, ct);
            Apply(effective, feedOverride);
        }

        var merchantOverride = await repository.GetByMerchantIdAsync(merchantId, ct);
        Apply(effective, merchantOverride);

        return effective;
    }

    private static void Apply(CorrelationSettings effective, CorrelationSettingsOverride? overrideSettings)
    {
        if (overrideSettings is null)
            return;

        if (overrideSettings.CorrelationAutoThreshold is { } correlationAutoThreshold)
            effective.CorrelationAutoThreshold = correlationAutoThreshold;

        if (overrideSettings.NewCoreProductThreshold is { } newCoreProductThreshold)
            effective.NewCoreProductThreshold = newCoreProductThreshold;

        if (overrideSettings.CandidateAutoPromoteMerchantCount is { } candidateAutoPromoteMerchantCount)
            effective.CandidateAutoPromoteMerchantCount = candidateAutoPromoteMerchantCount;
    }
}
