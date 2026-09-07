using TBS.Web.DataAccess.Models;

namespace TBS.Web.DataAccess;

/// <summary>Saved books and their price-alert settings.</summary>
public interface IWishlistRepository
{
    Task<IReadOnlyList<WishlistItem>> GetForUserAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Adds a book, or updates the alert settings if it is already saved.
    /// The catalogue snapshot is supplied by the caller, which is the only
    /// layer with access to the operational database.
    /// </summary>
    Task AddOrUpdateAsync(WishlistItem item, CancellationToken ct = default);

    Task RemoveAsync(Guid userId, int productId, CancellationToken ct = default);

    /// <summary>
    /// Refreshes the display snapshot for products that still exist. Called
    /// opportunistically on read; without it the snapshots drift and users are
    /// shown stale titles and covers indefinitely.
    /// </summary>
    Task RefreshSnapshotsAsync(IReadOnlyCollection<WishlistItem> items, CancellationToken ct = default);

    /// <summary>Users watching a product, for the price-drop alert sweep.</summary>
    Task<IReadOnlyList<WishlistItem>> GetWatchersForProductAsync(int productId, CancellationToken ct = default);
}
