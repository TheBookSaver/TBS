namespace TBS.Web.DataAccess.Models;

/// <summary>
/// A saved book, which also acts as the price-alert subscription.
/// Mirrors web.wishlist_items.
/// </summary>
public sealed class WishlistItem
{
    public long Id { get; set; }
    public Guid UserId { get; set; }

    /// <summary>core_products.id in the operational database; may be orphaned.</summary>
    public int ProductId { get; set; }

    /// <summary>Alert threshold. Null means no price target is set.</summary>
    public decimal? TargetPrice { get; set; }

    /// <summary>
    /// Currency the target was expressed in. Stored alongside the amount
    /// because a threshold is meaningless without it — "alert me under 10" is
    /// a different promise in GBP than in EUR.
    /// </summary>
    public string? TargetCurrency { get; set; }

    /// <summary>Alert on any decrease, independent of TargetPrice.</summary>
    public bool NotifyAnyDrop { get; set; }

    // ── Catalogue snapshot ───────────────────────────────────────────────────
    // Copied from the operational database when the item is saved and refreshed
    // opportunistically on read. Display-only: never treated as authoritative
    // while the product still exists. Its purpose is to keep an item that has
    // lost its product renderable, so a saved list never appears to lose
    // entries — which users read as data loss.

    public string TitleSnapshot { get; set; } = string.Empty;
    public string AuthorSnapshot { get; set; } = string.Empty;
    public string? ImageSnapshot { get; set; }
    public DateTime? SnapshotAt { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
