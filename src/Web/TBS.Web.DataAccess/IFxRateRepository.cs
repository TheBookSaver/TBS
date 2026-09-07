using TBS.Web.DataAccess.Models;

namespace TBS.Web.DataAccess;

/// <summary>Cached ECB reference rates for display-only currency conversion.</summary>
public interface IFxRateRepository
{
    /// <summary>
    /// Most recent rate for a pair, or null if none has been fetched. Callers
    /// must check the age of <see cref="FxRate.EcbDate"/> and suppress the
    /// converted figure when it is too old, rather than showing a stale number
    /// as though it were current.
    /// </summary>
    Task<FxRate?> GetLatestAsync(string baseCurrency, string quoteCurrency, CancellationToken ct = default);

    Task<IReadOnlyList<FxRate>> GetLatestForBaseAsync(string baseCurrency, CancellationToken ct = default);

    /// <summary>Stores rates for one publication date. Re-fetching the same date is an upsert.</summary>
    Task UpsertAsync(IReadOnlyCollection<FxRate> rates, CancellationToken ct = default);
}
