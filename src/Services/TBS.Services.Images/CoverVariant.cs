namespace TBS.Services.Images;

/// <summary>
/// The three display sizes fixed by page design and recorded in ADR-0028. Declared once,
/// here, because the same ladder governs transcoding, storage paths and the nginx config;
/// three independent copies of these numbers would drift.
///
/// The ladder doubles deliberately, so each variant is the DPR-2 source for the tier below
/// it and a <c>srcset</c> needs only these three stored assets.
/// </summary>
/// <param name="Name">URL segment, e.g. "detail". Must match TBS.Web.Api's CoverUrlBuilder.</param>
/// <param name="Suffix">
/// Single-character filename suffix, e.g. "d" in 00000f0b-d.jpg. Short because it is repeated
/// across ~280M directory entries, where every byte of every filename is stored.
/// </param>
public sealed record CoverVariant(string Name, string Suffix, int Width, int Height)
{
    /// <summary>Detail page hero cover. The LCP element, and the mobile DPR-2 source.</summary>
    public static readonly CoverVariant Detail = new("detail", "d", 400, 600);

    /// <summary>Search grid (24 per view) and home rails. Highest volume by far.</summary>
    public static readonly CoverVariant Card = new("card", "c", 200, 300);

    /// <summary>Wishlist rows, related strips, zero-result recovery block.</summary>
    public static readonly CoverVariant Thumb = new("thumb", "t", 100, 150);

    /// <summary>Largest first: acquisition generates them in this order from one decode.</summary>
    public static readonly IReadOnlyList<CoverVariant> All = [Detail, Card, Thumb];
}

/// <summary>
/// Storage formats. ADR-0028 makes this tiered rather than blanket: the hot set gets all
/// three, the long tail gets MozJPEG only, because 70M products make AVIF arithmetically
/// impossible while the LCP requirement is real on the pages anyone actually loads.
/// </summary>
public enum CoverFormat
{
    /// <summary>Long-tail baseline. Quality 80-85, 4:2:0, progressive per ADR-0028.</summary>
    Jpeg = 0,

    /// <summary>Hot set. Deferred - not rejected - for the long tail.</summary>
    WebP = 1,

    /// <summary>Hot set only. Rejected outright for the long tail on encode cost.</summary>
    Avif = 2,
}

/// <summary>
/// Which formats a product's covers are stored in. Promotion between tiers is a data-driven
/// operation per ADR-0028: entering the hot set regenerates the extra formats from the
/// retained original, with no re-crawl.
/// </summary>
public enum CoverTier
{
    /// <summary>Everything else. MozJPEG only.</summary>
    LongTail = 0,

    /// <summary>The popular subset destined for a commercial CDN. AVIF + WebP + MozJPEG.</summary>
    Hot = 1,
}

public static class CoverTierFormats
{
    private static readonly CoverFormat[] LongTailFormats = [CoverFormat.Jpeg];
    private static readonly CoverFormat[] HotFormats = [CoverFormat.Avif, CoverFormat.WebP, CoverFormat.Jpeg];

    public static IReadOnlyList<CoverFormat> For(CoverTier tier) =>
        tier == CoverTier.Hot ? HotFormats : LongTailFormats;
}
