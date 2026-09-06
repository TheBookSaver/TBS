using System.Threading;
using System.Threading.Tasks;
using TBS.DataModel.Settings;

namespace TBS.DataAccess.PostgreSQL
{
    public interface ICorrelationSettingsRepository
    {
        /// <summary>Loads the single global correlation_settings row. Always exists (seeded by migration).</summary>
        Task<CorrelationSettings> GetGlobalAsync(CancellationToken ct = default);

        Task<CorrelationSettingsOverride?> GetByMerchantIdAsync(int merchantId, CancellationToken ct = default);

        Task<CorrelationSettingsOverride?> GetByMerchantFeedIdAsync(int merchantFeedId, CancellationToken ct = default);

        Task UpsertGlobalAsync(CorrelationSettings settings, CancellationToken ct = default);

        Task UpsertMerchantOverrideAsync(int merchantId, CorrelationSettingsOverride settings, CancellationToken ct = default);

        Task UpsertMerchantFeedOverrideAsync(int merchantFeedId, CorrelationSettingsOverride settings, CancellationToken ct = default);
    }
}
