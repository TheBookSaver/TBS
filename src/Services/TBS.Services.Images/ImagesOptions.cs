namespace TBS.Services.Images;

/// <summary>
/// Configuration for cover acquisition. Bound from the "Images" configuration section.
/// </summary>
public sealed class ImagesOptions
{
    public const string SectionName = "Images";

    /// <summary>
    /// Root of the storage bind mount. ADR-0016 requires host bind mounts for stateful
    /// services; ADR-0028 sizes this at roughly 10 TB on day one.
    /// </summary>
    public string StorageRoot { get; set; } = "/var/lib/tbs/covers";

    /// <summary>
    /// Default politeness delay between consecutive requests to the same merchant. This is
    /// pacing between requests, not a revisit cadence - ADR-0028 has no periodic re-fetch.
    /// Overridden per merchant by <see cref="MerchantRequestDelays"/>.
    /// </summary>
    public TimeSpan DefaultMerchantRequestDelay { get; set; } = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// Per-merchant overrides, keyed by merchant id. ADR-0028 warns that backfill duration is
    /// set by the largest merchant rather than by total throughput - one marketplace holding
    /// 30M covers is ~87 days at 250 ms however much parallelism exists elsewhere - so the
    /// delay for the biggest sources is the single most important number here.
    /// </summary>
    public Dictionary<int, TimeSpan> MerchantRequestDelays { get; set; } = [];

    /// <summary>Cap on a single source image download. Guards against hostile or broken sources.</summary>
    public long MaxSourceBytes { get; set; } = 16 * 1024 * 1024;

    /// <summary>Timeout for one source image fetch.</summary>
    public TimeSpan FetchTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// JPEG quality for MozJPEG encoding. ADR-0028 specifies 80-85.
    /// </summary>
    public int JpegQuality { get; set; } = 82;

    /// <summary>WebP quality for the hot set. Roughly perceptually comparable to JPEG at the same number.</summary>
    public int WebpQuality { get; set; } = 80;

    /// <summary>
    /// AVIF quality for the hot set. AVIF holds quality at lower numbers than JPEG, so this
    /// is deliberately below <see cref="JpegQuality"/> rather than matched to it.
    /// </summary>
    public int AvifQuality { get; set; } = 63;

    /// <summary>
    /// AVIF encoder effort, 0-9. Encode time rises steeply with this value, which is why
    /// ADR-0028 confines AVIF to the hot set; the long tail never pays it.
    /// </summary>
    public int AvifEffort { get; set; } = 4;
}
