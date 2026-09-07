using TBS.Web.DataAccess.Models;

namespace TBS.Web.DataAccess;

/// <summary>
/// Access to merchant panel permissions.
///
/// This is the authorisation boundary for all merchant data. Callers must
/// resolve the set of permitted merchant ids through this repository and filter
/// queries by the result. A merchant id taken from the request — route, query
/// string or body — must never reach a query unverified, or merchant A can read
/// merchant B's commercial data by editing a URL.
/// </summary>
public interface IMerchantUserRepository
{
    /// <summary>Merchant ids this user may access. Empty when the user is not a merchant.</summary>
    Task<IReadOnlyList<int>> GetMerchantIdsForUserAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// The user's role for a merchant, or null if they have no access.
    /// Returning null rather than a default role keeps the check failing closed.
    /// </summary>
    Task<string?> GetRoleAsync(Guid userId, int merchantId, CancellationToken ct = default);

    Task<IReadOnlyList<MerchantUser>> GetForMerchantAsync(int merchantId, CancellationToken ct = default);

    Task UpsertAsync(Guid userId, int merchantId, string role, CancellationToken ct = default);

    Task RemoveAsync(Guid userId, int merchantId, CancellationToken ct = default);
}
