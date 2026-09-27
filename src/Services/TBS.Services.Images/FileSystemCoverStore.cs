using Microsoft.Extensions.Options;

namespace TBS.Services.Images;

/// <summary>
/// Stores originals and variants on the host bind mount (ADR-0016 for stateful services,
/// ADR-0028 for the ~10 TB sizing).
///
/// Layout, for core product 1234567:
/// <code>
///   {root}/originals/12/34/1234567
///   {root}/variants/12/34/1234567/detail.jpg
///   {root}/variants/12/34/1234567/detail.webp
/// </code>
///
/// Two points of design:
///
/// The two-level fan-out exists because ~70M products in one directory is unusable on any
/// filesystem; the shards come from the id so no lookup is needed to find a path.
///
/// The *stored* files carry extensions but the *served* URLs do not. nginx maps an
/// extensionless request to a stored variant by Accept-header content negotiation, so the
/// extension is an implementation detail of the disk layout and must never reach the HTML.
/// </summary>
public sealed class FileSystemCoverStore(IOptions<ImagesOptions> options) : ICoverStore
{
    private readonly ImagesOptions _options = options.Value;

    public async Task SaveOriginalAsync(int coreProductId, byte[] content, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        var path = OriginalPath(coreProductId);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await WriteAtomicAsync(path, content, ct).ConfigureAwait(false);
    }

    public async Task SaveVariantAsync(int coreProductId, TranscodedCover cover, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(cover);

        var path = VariantPath(coreProductId, cover.Variant, cover.Format);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await WriteAtomicAsync(path, cover.Content, ct).ConfigureAwait(false);
    }

    public Task<bool> HasOriginalAsync(int coreProductId, CancellationToken ct = default) =>
        Task.FromResult(File.Exists(OriginalPath(coreProductId)));

    public Task DeleteAsync(int coreProductId, CancellationToken ct = default)
    {
        // Variants first, then the original. If this is interrupted midway, what survives is
        // an original with no variants - which serves nothing to visitors and will be
        // regenerated or removed on a later pass. The reverse order could leave variants
        // being served with no original backing them.
        //
        // Deleted by name rather than by directory: there is no per-product directory any
        // more, so every (variant, format) pair is removed explicitly.
        foreach (var variant in CoverVariant.All)
        {
            foreach (var format in Enum.GetValues<CoverFormat>())
            {
                var path = VariantPath(coreProductId, variant, format);
                if (File.Exists(path))
                    File.Delete(path);
            }
        }

        var original = OriginalPath(coreProductId);
        if (File.Exists(original))
            File.Delete(original);

        return Task.CompletedTask;
    }

    private string OriginalPath(int coreProductId) =>
        Path.Combine(_options.StorageRoot, "originals", ShardPath(coreProductId), HexId(coreProductId));

    private string VariantPath(int coreProductId, CoverVariant variant, CoverFormat format) =>
        Path.Combine(
            _options.StorageRoot, "variants", ShardPath(coreProductId),
            $"{HexId(coreProductId)}-{variant.Suffix}{Extension(format)}");

    /// <summary>
    /// The id as eight lowercase hex digits, e.g. 3851 becomes 00000f0b.
    ///
    /// Hex rather than decimal because two hex characters give 256 shard buckets against 100,
    /// so two levels reach ~65k directories instead of 10k - enough fan-out to keep directory
    /// sizes reasonable at ~280M files without needing a third level.
    ///
    /// Fixed width, so there is exactly one canonical form per id: an unpadded URL would let
    /// /covers/f0b and /covers/0f0b address the same image, splitting CDN caches and creating
    /// duplicate URLs for search engines. Lowercase and single-case, because a mixed-case
    /// encoding would collide on case-insensitive filesystems - two distinct ids resolving to
    /// one file on a Windows development machine but not on the Linux server.
    /// </summary>
    private static string HexId(int coreProductId) => coreProductId.ToString("x8");

    /// <summary>
    /// Two levels taken from the low-order hex digits: 00000f0b becomes 0b/0f.
    ///
    /// Low-order rather than high-order because ids are sequential: high-order digits would
    /// fill one shard at a time, which is exactly the pathology the fan-out exists to avoid.
    ///
    /// There is deliberately no per-product directory. One directory per product would mean
    /// 70M directories at full catalogue size - roughly 280 GB of directory overhead storing
    /// nothing, plus 70M inodes - to hold three files each.
    /// </summary>
    private static string ShardPath(int coreProductId)
    {
        var hex = HexId(coreProductId);
        return Path.Combine(hex[6..8], hex[4..6]);
    }

    private static string Extension(CoverFormat format) => format switch
    {
        CoverFormat.Jpeg => ".jpg",
        CoverFormat.WebP => ".webp",
        CoverFormat.Avif => ".avif",
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown cover format."),
    };

    /// <summary>
    /// Write to a temporary file then move into place, so an interrupted backfill cannot
    /// leave a half-written image that later looks complete. Over a backfill measured in
    /// months, interruptions are certain rather than hypothetical.
    /// </summary>
    private static async Task WriteAtomicAsync(string path, byte[] content, CancellationToken ct)
    {
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            await File.WriteAllBytesAsync(temp, content, ct).ConfigureAwait(false);
            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            if (File.Exists(temp))
                File.Delete(temp);
            throw;
        }
    }
}
