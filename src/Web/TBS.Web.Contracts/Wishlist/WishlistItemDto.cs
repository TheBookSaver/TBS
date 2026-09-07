namespace TBS.Web.Contracts.Wishlist;

/// <summary>A saved book.</summary>
/// <param name="ProductId">CoreProduct id.</param>
/// <param name="Slug">Slug for the product link. Empty when the product is unavailable.</param>
/// <param name="Title">
/// Title for display. Falls back to the stored snapshot when the product is no
/// longer in the catalogue, so a saved list never appears to lose entries.
/// </param>
/// <param name="Author">Author for display, snapshot-backed in the same way.</param>
/// <param name="ImageUrl">Cover image, snapshot-backed, or null.</param>
/// <param name="FromPrice">Cheapest current offer, or null when unavailable.</param>
/// <param name="Available">
/// False when the product could not be resolved in the catalogue. The UI shows
/// the item greyed out with a remove button rather than hiding it, because
/// silently dropping a saved book reads as data loss to the user.
/// </param>
/// <param name="TargetPrice">Alert threshold, or null.</param>
/// <param name="TargetCurrency">Currency the threshold was set in.</param>
/// <param name="NotifyAnyDrop">Alert on any decrease.</param>
/// <param name="AddedAt">When the book was saved.</param>
public sealed record WishlistItemDto(
    int ProductId,
    string Slug,
    string Title,
    string Author,
    string? ImageUrl,
    PriceDto? FromPrice,
    bool Available,
    decimal? TargetPrice,
    string? TargetCurrency,
    bool NotifyAnyDrop,
    DateTime AddedAt);

/// <summary>Adds a book to the wishlist, or updates its alert settings.</summary>
public sealed record SaveWishlistItemRequest(
    int ProductId,
    decimal? TargetPrice = null,
    string? TargetCurrency = null,
    bool NotifyAnyDrop = false);
