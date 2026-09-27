namespace TBS.Web.Api.Services;

/// <summary>
/// Builds the public URL for a self-hosted cover image.
///
/// EXTENSIONLESS, ALWAYS. Per ADR-0028 and the repository-wide rule, HTML never names
/// .jpg/.webp/.avif: nginx selects among the stored variants by Accept-header content
/// negotiation. Naming a format here would pin every visitor to one encoding and defeat the
/// negotiation entirely.
///
/// KEYED ON CORE PRODUCT ID, not ISBN. The storage layout shards on the core product id
/// (see FileSystemCoverStore), so nginx can derive the on-disk path arithmetically from the
/// URL with no database lookup.
///
/// SIZE IS EXPLICIT IN THE PATH, format is not. Accept negotiation selects among AVIF, WebP
/// and JPEG; nothing in a request tells a server which of the three stored SIZES is wanted.
/// A single /covers/{id} URL would leave nginx with three candidate files and no way to
/// choose, and would make a srcset impossible.
///
///   /covers/{id:x8}/detail  ->  {root}/variants/{s1}/{s2}/{id:x8}-d.{avif|webp|jpg}
///   /covers/{id:x8}/card    ->  ...-c.{...}
///   /covers/{id:x8}/thumb   ->  ...-t.{...}
///
/// where s1 and s2 are the low-order hex pairs of the id. Because the URL carries the id in
/// the same encoding the paths use, nginx derives the whole path from regex captures with no
/// arithmetic - so this needs stock nginx rather than OpenResty.
/// or a second storage layout, and the id is what the acquisition pipeline already writes.
/// </summary>
/// UNCONDITIONAL. The URL is emitted for every product, without asking whether a cover was
/// actually acquired. nginx resolves it against the filesystem and falls back to the
/// placeholder when nothing is stored.
///
/// That alternative was considered and rejected: carrying a "has cover" flag on
/// BookDocument would duplicate a filesystem fact into Elasticsearch, where it would be
/// eventually consistent and therefore routinely wrong - a freshly acquired cover would
/// render as a placeholder until the next sync, and a taken-down one would render as a
/// broken image until the flag caught up. It would also require a third watermark path in
/// ElasticSync, because acquiring a cover does not move core_products.updated_at. The
/// filesystem is the authority; nginx should ask it directly.
///
/// REQUIRES nginx to serve a placeholder when the path is absent, e.g.
///   location /covers/ { try_files $uri /static/cover-placeholder; }
/// Without that fallback, every coverless product renders a 404 rather than a placeholder.
/// </summary>
public static class CoverUrlBuilder
{
    public const string BasePath = "/covers";

    /// <summary>
    /// Variant segment names. These MUST match CoverVariant.Name in TBS.Services.Images,
    /// which is what names the files on disk. They are duplicated as literals rather than
    /// shared, because TBS.Web.Api must not take a dependency on the ingestion service just
    /// to spell three words - but a change on either side breaks image delivery silently,
    /// so they are asserted by the end-to-end tests.
    /// </summary>
    public const string ThumbVariant = "thumb";
    public const string CardVariant = "card";
    public const string DetailVariant = "detail";

    /// <summary>
    /// The cover URL for one variant, e.g. /covers/00000f0b/detail.
    ///
    /// The id is eight lowercase hex digits. Hex because the storage shard is taken from its
    /// low-order characters, and two hex characters give 256 buckets against decimal's 100.
    /// Fixed width so there is exactly one canonical URL per image: an unpadded form would
    /// let /covers/f0b and /covers/0f0b address the same bytes, splitting CDN caches and
    /// creating duplicate URLs for search engines. The padding is applied here, once, so
    /// nginx does pure pattern matching and never has to transform the value.
    ///
    /// The size is explicit in the path because Accept negotiation selects FORMAT only -
    /// no request header tells nginx whether the caller wants 400x600 or 100x150. Distinct
    /// per-size URLs are also what makes a srcset possible, which is the entire point of
    /// the doubling ladder in ADR-0028.
    ///
    /// Null only for an invalid id, never as a "no cover available" signal.
    /// </summary>
    public static string? Build(int coreProductId, string variant) =>
        coreProductId > 0 ? $"{BasePath}/{coreProductId:x8}/{variant}" : null;

    /// <summary>400x600. The product page hero, and the LCP element.</summary>
    public static string? ForDetail(int coreProductId) => Build(coreProductId, DetailVariant);

    /// <summary>200x300. Search grid and home rails.</summary>
    public static string? ForCard(int coreProductId) => Build(coreProductId, CardVariant);

    /// <summary>100x150. Wishlist rows and related strips.</summary>
    public static string? ForThumb(int coreProductId) => Build(coreProductId, ThumbVariant);
}
