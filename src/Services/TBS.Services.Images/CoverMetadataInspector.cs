using System.Text;
using NetVips;

namespace TBS.Services.Images;

/// <summary>
/// What rights-related metadata a fetched original carries.
///
/// IMPORTANT: this is a description of metadata, NOT a determination of rights. Copyright
/// subsists automatically without notice or registration, so an image reporting
/// <see cref="HasCopyrightField"/> == false is not thereby uncopyrighted - merchant CDNs
/// routinely strip metadata for performance, and every one of the three sample covers
/// examined during design carried none while plainly being copyrighted publisher artwork.
///
/// The filter built on this reduces exposure to claims about removing Copyright Management
/// Information. It says nothing about the right to reproduce or redistribute the artwork,
/// which is governed by the per-merchant agreement behind Merchant.CoverRehostingPermitted.
/// </summary>
/// <param name="HasExifCopyright">EXIF Copyright or Artist tag present.</param>
/// <param name="HasXmpRights">XMP packet contains dc:rights, xmpRights or a Photoshop copyright field.</param>
/// <param name="HasIptc">An IPTC block is present. Treated as rights-bearing without parsing it.</param>
/// <param name="HasProvenance">C2PA / Content Credentials or an IPTC digital-source-type marker is present.</param>
/// <param name="MetadataBytes">Total size of the EXIF/XMP/IPTC/ICC/thumbnail blocks.</param>
public sealed record CoverMetadata(
    bool HasExifCopyright,
    bool HasXmpRights,
    bool HasIptc,
    bool HasProvenance,
    long MetadataBytes)
{
    /// <summary>True when any rights-related field was found.</summary>
    public bool HasCopyrightField => HasExifCopyright || HasXmpRights || HasIptc || HasProvenance;
}

public interface ICoverMetadataInspector
{
    /// <summary>
    /// Inspects a fetched original. Returns null when the bytes cannot be opened as an image,
    /// which the caller should treat as a failed candidate rather than a clean one.
    /// </summary>
    CoverMetadata? Inspect(byte[] original);
}

/// <summary>
/// libvips implementation. Reads header metadata only - the pixel data is never decoded, so
/// this costs a header parse rather than a full decode.
/// </summary>
public sealed class VipsCoverMetadataInspector : ICoverMetadataInspector
{
    private static readonly string[] RightsMarkers =
    [
        "dc:rights", "xmpRights", "photoshop:Copyright", "<xapRights", "plus:",
    ];

    /// <summary>
    /// C2PA / Content Credentials and IPTC digital-source-type markers, which is where
    /// AI-generation provenance lives.
    /// </summary>
    private static readonly string[] ProvenanceMarkers =
    [
        "c2pa", "contentauth", "digitalSourceType", "trainedAlgorithmicMedia", "jumbf",
    ];

    private static readonly string[] MetadataBlocks =
    [
        "exif-data", "xmp-data", "iptc-data", "icc-profile-data", "jpeg-thumbnail-data",
    ];

    public CoverMetadata? Inspect(byte[] original)
    {
        ArgumentNullException.ThrowIfNull(original);

        try
        {
            using var image = Image.NewFromBuffer(original, access: Enums.Access.Sequential);

            var hasExifCopyright =
                image.Contains("exif-ifd0-Copyright") || image.Contains("exif-ifd0-Artist");

            var hasXmpRights = false;
            var hasProvenance = false;
            if (image.Contains("xmp-data") && image.Get("xmp-data") is byte[] xmp)
            {
                // XMP packets are plain UTF-8 XML, so presence of a rights element can be
                // detected without an XMP parser.
                var text = Encoding.UTF8.GetString(xmp);
                hasXmpRights = RightsMarkers.Any(m => text.Contains(m, StringComparison.OrdinalIgnoreCase));
                hasProvenance = ProvenanceMarkers.Any(m => text.Contains(m, StringComparison.OrdinalIgnoreCase));
            }

            // C2PA manifests may also sit in their own field rather than inside XMP.
            if (!hasProvenance)
            {
                hasProvenance = image.GetFields().Any(f =>
                    ProvenanceMarkers.Any(m => f.Contains(m, StringComparison.OrdinalIgnoreCase)));
            }

            // IPTC IIM is binary and would need real parsing to find record 2:116. Presence is
            // treated as rights-bearing, which is the conservative direction for this filter.
            var hasIptc = image.Contains("iptc-data");

            long metadataBytes = 0;
            foreach (var block in MetadataBlocks)
            {
                if (image.Contains(block) && image.Get(block) is byte[] b)
                    metadataBytes += b.Length;
            }

            return new CoverMetadata(hasExifCopyright, hasXmpRights, hasIptc, hasProvenance, metadataBytes);
        }
        catch (VipsException)
        {
            return null;
        }
    }
}
