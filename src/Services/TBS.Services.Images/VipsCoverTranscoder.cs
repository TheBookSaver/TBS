using Microsoft.Extensions.Options;
using NetVips;

namespace TBS.Services.Images;

/// <summary>
/// libvips implementation of the ADR-0028 variant ladder.
///
/// libvips is used rather than ImageMagick because its prebuilt binaries are compiled
/// against MozJPEG, which ADR-0028 specifies. ImageMagick links libjpeg-turbo, where
/// trellis quantisation - the source of most of MozJPEG's gain - is unreachable at any
/// setting. Measured on real covers, this combination produced ~20% smaller JPEGs than the
/// previous Magick.NET path at ~1.2x the encode time; see Directory.Packages.props.
///
/// <see cref="Image.ThumbnailBuffer(byte[], int, int?, Enums.Size, bool, Enums.Interesting,
/// bool, string, Enums.FailOn)"/> is used rather than load-then-resize because it applies
/// shrink-on-load: the JPEG decoder is asked for a reduced-size image directly, so a large
/// original is never fully decoded into memory. Across ~210M encode operations that is the
/// difference that matters most.
/// </summary>
public sealed class VipsCoverTranscoder(
    IOptions<ImagesOptions> options) : ICoverTranscoder
{
    private readonly ImagesOptions _options = options.Value;

    public Task<IReadOnlyList<TranscodedCover>> TranscodeAsync(
        byte[] original, CoverTier tier, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(original);

        var formats = CoverTierFormats.For(tier);
        var results = new List<TranscodedCover>(CoverVariant.All.Count * formats.Count);

        foreach (var variant in CoverVariant.All)
        {
            ct.ThrowIfCancellationRequested();

            // Fit inside the box preserving aspect ratio, and never upscale: covers are not
            // uniformly 2:3, and enlarging a small original only wastes bytes.
            using var thumb = Image.ThumbnailBuffer(
                original, variant.Width, height: variant.Height, size: Enums.Size.Down);

            // Convert through any embedded ICC profile rather than merely relabelling, and do
            // it BEFORE metadata is discarded on save. An AdobeRGB cover whose profile is
            // stripped without conversion renders visibly flat and desaturated, because
            // browsers assume sRGB when no profile is present. Images with no profile are
            // already sRGB by assumption and need no transform.
            using var managed = thumb.Contains("icc-profile-data")
                ? thumb.IccTransform("srgb", embedded: true)
                : thumb.Copy();

            // Drop any alpha and force sRGB so output is predictable regardless of what the
            // merchant supplied. Orientation is handled by thumbnail's autorotate.
            //
            // Flattened onto WHITE explicitly: libvips defaults the flatten background to
            // black, so a cover with transparency - common on PNG jackets - composites onto
            // black and renders as a dark box on the page. JPEG has no alpha channel, so
            // something must be chosen here, and white matches the page surface.
            using var flattened = managed.Bands == 4
                ? managed.Flatten(new double[] { 255, 255, 255 })
                : managed.Copy();
            using var srgb = flattened.Colourspace(Enums.Interpretation.Srgb);

            // The detail variant retains EXIF, which would otherwise carry the original
            // Orientation tag forward. ThumbnailBuffer has ALREADY rotated the pixels, so a
            // surviving tag would make browsers rotate a second time. Remove it explicitly
            // rather than relying on autorot having cleared it. Metadata edits in NetVips go
            // through Mutate.
            using var image = srgb.Mutate(m =>
            {
                if (m.Contains("orientation")) m.Remove("orientation");
                if (m.Contains("exif-ifd0-Orientation")) m.Remove("exif-ifd0-Orientation");
            });

            foreach (var format in formats)
            {
                ct.ThrowIfCancellationRequested();
                results.Add(new TranscodedCover(variant, format, Encode(image, variant, format)));
            }
        }

        return Task.FromResult<IReadOnlyList<TranscodedCover>>(results);
    }

    /// <summary>
    /// Per-variant metadata policy.
    ///
    /// Detail (400x600) retains EXIF, XMP and IPTC, so rights metadata survives on the only
    /// variant large enough to be a usable reproduction. Card and thumb strip everything:
    /// an XMP packet padded to a few KB would be a significant fraction of a 5 KB thumb, and
    /// those sizes are too small to serve as reproductions anyway.
    ///
    /// ICC is stripped on every variant, detail included, because IccTransform has already
    /// baked sRGB into the pixels - retaining the profile adds bytes and says nothing new.
    ///
    /// Originals are never passed through here; they are stored byte-for-byte as fetched.
    /// </summary>
    private static Enums.ForeignKeep KeepFor(CoverVariant variant) =>
        variant == CoverVariant.Detail
            ? Enums.ForeignKeep.Exif | Enums.ForeignKeep.Xmp | Enums.ForeignKeep.Iptc
            : Enums.ForeignKeep.None;

    private byte[] Encode(Image image, CoverVariant variant, CoverFormat format)
    {
        var keep = KeepFor(variant);

        return format switch
        {
            // ADR-0028: MozJPEG at quality 80-85, 4:2:0 chroma subsampling, progressive.
            // trellisQuant/overshootDeringing/optimizeScans are the MozJPEG-specific options
            // and are inert unless libvips was built against MozJPEG - which NetVips.Native is.
            CoverFormat.Jpeg => image.JpegsaveBuffer(
                q: _options.JpegQuality,
                subsampleMode: Enums.ForeignSubsample.On,
                interlace: true,
                trellisQuant: true,
                overshootDeringing: true,
                optimizeScans: true,
                optimizeCoding: true,
                keep: keep),

            CoverFormat.WebP => image.WebpsaveBuffer(q: _options.WebpQuality, keep: keep),

            CoverFormat.Avif => image.HeifsaveBuffer(
                q: _options.AvifQuality,
                compression: Enums.ForeignHeifCompression.Av1,
                effort: _options.AvifEffort,
                keep: keep),

            _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown cover format."),
        };
    }
}
