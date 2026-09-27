namespace TBS.Web.Contracts.Products;

/// <summary>
/// One merchant's offer on the product page.
///
/// Unlike the "from" price on the results grid, these are read live from
/// ClickHouse, because this is the number the user acts on.
/// </summary>
/// <param name="MerchantId">Merchant offering the book.</param>
/// <param name="MerchantName">Display name.</param>
/// <param name="MerchantLogoUrl">Logo, or null for a text fallback.</param>
/// <param name="Price">Offer price. The merchant's own currency is authoritative.</param>
/// <param name="Availability">Raw feed availability, e.g. "in stock". Null when unstated.</param>
/// <param name="Condition">"new", "used", "refurbished", or null.</param>
/// <param name="ShipsToCountries">
/// ISO 3166-1 alpha-2 codes the merchant ships to. Empty means the merchant
/// has declared no restrictions.
///
/// The raw list is returned rather than a computed "ships to you" flag,
/// because the flag would depend on the visitor and make the whole product
/// response vary by region — either fragmenting the ISR cache per country or
/// serving one visitor's regional view to another. Sending the data and
/// evaluating it in the browser keeps one cached response for everyone.
///
/// It also guarantees the crawler receives the complete offer list: with no
/// region known, nothing is filtered out, and that render is the one that gets
/// indexed.
/// </param>
/// <param name="OutPath">
/// Server-generated path to the affiliate redirect, e.g. /out/1234/56.
///
/// Deliberately deterministic — it contains no click id. Minting one per render
/// would make every response body unique and defeat the ISR caching the product
/// pages depend on. The click id is generated inside the redirect instead,
/// which is also the only place it can be recorded atomically with the click.
///
/// Never a direct merchant link: the redirect is where the click is recorded
/// and where affiliate parameters are attached, and the frontend must not be
/// able to bypass it.
/// </param>
public sealed record OfferDto(
    int MerchantId,
    string MerchantName,
    string? MerchantLogoUrl,
    PriceDto Price,
    string? Availability,
    string? Condition,
    IReadOnlyList<string> ShipsToCountries,
    string OutPath);

/// <summary>Structured-data payload for the product page.</summary>
/// <param name="LowPrice">Cheapest current offer.</param>
/// <param name="HighPrice">Most expensive current offer.</param>
/// <param name="PriceCurrency">
/// Currency the aggregate is expressed in. Google's AggregateOffer requires a
/// single currency, so offers in other currencies are excluded from the
/// aggregate rather than converted — publishing a converted figure as
/// structured data would be asserting a price that cannot be paid.
/// </param>
/// <param name="OfferCount">Offers included in the aggregate.</param>
public sealed record AggregateOfferDto(
    decimal LowPrice,
    decimal HighPrice,
    string PriceCurrency,
    int OfferCount);

/// <summary>A product page.</summary>
/// <param name="Id">CoreProduct id.</param>
/// <param name="Slug">Canonical slug; combined with Id to form /book/{slug}-{id}.</param>
/// <param name="CanonicalPath">
/// Canonical URL for this product. Returned even when the request arrived with
/// a stale slug, so the page can either declare the canonical or redirect —
/// title corrections must never turn an indexed URL into a 404.
/// </param>
/// <param name="Title">Book title.</param>
/// <param name="Author">Primary author, empty when unknown.</param>
/// <param name="Publisher">Publisher, or null.</param>
/// <param name="Isbn">ISBN-13 where known. Used as the gtin13 in structured data.</param>
/// <param name="Description">Description, or null.</param>
/// <param name="ImageUrl">
/// Extensionless cover URL, /covers/{id}. Always populated for a valid product: whether a
/// cover was actually acquired is resolved by nginx against the filesystem, which falls back
/// to a placeholder when nothing is stored.
///
/// Note for structured data: because this is unconditional, using it directly as the
/// schema.org image property will assert a placeholder for coverless books. Omitting the
/// property may be preferable there - see CoverUrlBuilder.
/// </param>
/// <param name="Category">Primary category.</param>
/// <param name="Offers">Live offers, cheapest eligible first.</param>
/// <param name="Aggregate">Structured-data aggregate, or null when there are no offers.</param>
/// <param name="InWishlist">Whether the signed-in user has saved this book. False when anonymous.</param>
public sealed record ProductDetailResponse(
    int Id,
    string Slug,
    string CanonicalPath,
    string Title,
    string Author,
    string? Publisher,
    string? Isbn,
    string? Description,
    string? ImageUrl,
    string? Category,
    IReadOnlyList<OfferDto> Offers,
    AggregateOfferDto? Aggregate,
    bool InWishlist);
