using TBS.Web.DataAccess.Models;
using Dapper;

namespace TBS.Web.DataAccess;

/// <inheritdoc cref="IWishlistRepository"/>
public sealed class WishlistRepository(WebConnectionFactory connections) : IWishlistRepository
{
    static WishlistRepository() => WebDataAccessInitializer.Ensure();

    private const string SelectColumns = """
        id, user_id, product_id, target_price, target_currency, notify_any_drop,
        title_snapshot, author_snapshot, image_snapshot, snapshot_at,
        created_at, updated_at
        """;

    public async Task<IReadOnlyList<WishlistItem>> GetForUserAsync(
        Guid userId, CancellationToken ct = default)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM web.wishlist_items
            WHERE user_id = @UserId
            ORDER BY created_at DESC
            """;

        await using var conn = connections.CreateConnection();
        var rows = await conn.QueryAsync<WishlistItem>(
            new CommandDefinition(sql, new { UserId = userId }, cancellationToken: ct));

        return rows.AsList();
    }

    public async Task AddOrUpdateAsync(WishlistItem item, CancellationToken ct = default)
    {
        // The snapshot columns are only overwritten when the caller actually
        // supplied one. COALESCE on the incoming value means a save attempted
        // while the catalogue lookup failed degrades to keeping the previous
        // snapshot, rather than blanking a row that was rendering correctly.
        const string sql = """
            INSERT INTO web.wishlist_items
                (user_id, product_id, target_price, target_currency, notify_any_drop,
                 title_snapshot, author_snapshot, image_snapshot, snapshot_at)
            VALUES
                (@UserId, @ProductId, @TargetPrice, @TargetCurrency, @NotifyAnyDrop,
                 COALESCE(@TitleSnapshot, ''), COALESCE(@AuthorSnapshot, ''), @ImageSnapshot, @SnapshotAt)
            ON CONFLICT (user_id, product_id) DO UPDATE SET
                target_price     = EXCLUDED.target_price,
                target_currency  = EXCLUDED.target_currency,
                notify_any_drop  = EXCLUDED.notify_any_drop,
                title_snapshot   = CASE WHEN EXCLUDED.title_snapshot  <> '' THEN EXCLUDED.title_snapshot  ELSE web.wishlist_items.title_snapshot  END,
                author_snapshot  = CASE WHEN EXCLUDED.author_snapshot <> '' THEN EXCLUDED.author_snapshot ELSE web.wishlist_items.author_snapshot END,
                image_snapshot   = COALESCE(EXCLUDED.image_snapshot, web.wishlist_items.image_snapshot),
                snapshot_at      = COALESCE(EXCLUDED.snapshot_at, web.wishlist_items.snapshot_at)
            """;

        await using var conn = connections.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(sql, item, cancellationToken: ct));
    }

    public async Task RemoveAsync(Guid userId, int productId, CancellationToken ct = default)
    {
        const string sql = """
            DELETE FROM web.wishlist_items
            WHERE user_id = @UserId AND product_id = @ProductId
            """;

        await using var conn = connections.CreateConnection();
        await conn.ExecuteAsync(
            new CommandDefinition(sql, new { UserId = userId, ProductId = productId }, cancellationToken: ct));
    }

    public async Task RefreshSnapshotsAsync(
        IReadOnlyCollection<WishlistItem> items, CancellationToken ct = default)
    {
        if (items.Count == 0) return;

        // Keyed by id so a refresh cannot move a row between users.
        const string sql = """
            UPDATE web.wishlist_items SET
                title_snapshot  = @TitleSnapshot,
                author_snapshot = @AuthorSnapshot,
                image_snapshot  = @ImageSnapshot,
                snapshot_at     = @SnapshotAt
            WHERE id = @Id
            """;

        await using var conn = connections.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(sql, items, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<WishlistItem>> GetWatchersForProductAsync(
        int productId, CancellationToken ct = default)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM web.wishlist_items
            WHERE product_id = @ProductId
              AND (notify_any_drop = TRUE OR target_price IS NOT NULL)
            """;

        await using var conn = connections.CreateConnection();
        var rows = await conn.QueryAsync<WishlistItem>(
            new CommandDefinition(sql, new { ProductId = productId }, cancellationToken: ct));

        return rows.AsList();
    }
}
