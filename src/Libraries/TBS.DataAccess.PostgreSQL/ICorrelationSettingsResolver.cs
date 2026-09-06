using System.Threading;
using System.Threading.Tasks;
using TBS.DataModel.Settings;

namespace TBS.DataAccess.PostgreSQL
{
    public interface ICorrelationSettingsResolver
    {
        /// <summary>
        /// Resolves the effective CorrelationSettings for a given merchant/feed by merging, field
        /// by field: global correlation_settings &lt;- merchant_feed_correlation_settings &lt;-
        /// merchant_correlation_settings (merchant overrides win over feed overrides, which win
        /// over the global baseline).
        /// </summary>
        Task<CorrelationSettings> ResolveAsync(int merchantId, int? merchantFeedId, CancellationToken ct = default);
    }
}
