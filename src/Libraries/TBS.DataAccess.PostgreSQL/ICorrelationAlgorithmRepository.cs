using TBS.DataModel.Models;

namespace TBS.DataAccess.PostgreSQL
{
    public interface ICorrelationAlgorithmRepository
    {
        /// <summary>
        /// Returns all enabled algorithms ordered by execution_order,
        /// with settings_json deserialized into CorrelationAlgorithmSettings.
        /// </summary>
        Task<IReadOnlyList<CorrelationAlgorithmSettings>> GetEnabledAsync(CancellationToken ct = default);
    }
}
