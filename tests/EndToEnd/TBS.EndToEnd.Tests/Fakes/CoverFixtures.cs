using System.Text;
using NetVips;
using TBS.DataModel.Models;

namespace TBS.EndToEnd.Tests.Fakes;

/// <summary>
/// Builds cover images in memory for the acquisition walking skeleton, with and without
/// embedded rights metadata, so the ingestion policy can be exercised against real encoded
/// bytes rather than against a stub that merely claims to have metadata.
/// </summary>
public static class CoverFixtures
{
    public const int SourceWidth = 600;
    public const int SourceHeight = 900;

    private const string RightsXmp =
        """
        <?xpacket begin="" id="W5M0MpCehiHzreSzNTczkc9d"?>
        <x:xmpmeta xmlns:x="adobe:ns:meta/">
          <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#">
            <rdf:Description rdf:about=""
                xmlns:dc="http://purl.org/dc/elements/1.1/"
                xmlns:xmpRights="http://ns.adobe.com/xap/1.0/rights/">
              <dc:rights><rdf:Alt><rdf:li xml:lang="x-default">(c) Example Publisher</rdf:li></rdf:Alt></dc:rights>
              <xmpRights:Marked>True</xmpRights:Marked>
            </rdf:Description>
          </rdf:RDF>
        </x:xmpmeta>
        <?xpacket end="w"?>
        """;

    // Cached because the source uses Gaussnoise, which differs on every call. A test that
    // compares stored bytes against the fixture needs the fixture to be stable.
    private static readonly Lazy<byte[]> CleanBytes = new(BuildClean);
    private static readonly Lazy<byte[]> CopyrightedBytes = new(BuildCopyrighted);

    /// <summary>A cover carrying no metadata at all - the shape all three real samples had.</summary>
    public static byte[] CleanCover() => CleanBytes.Value;

    /// <summary>A cover carrying XMP dc:rights and xmpRights:Marked.</summary>
    public static byte[] CopyrightedCover() => CopyrightedBytes.Value;

    private static byte[] BuildClean()
    {
        using var image = BuildImage();
        return image.JpegsaveBuffer(q: 85, keep: Enums.ForeignKeep.None);
    }

    private static byte[] BuildCopyrighted()
    {
        using var image = BuildImage();
        // Set(string, object) only updates an existing item; creating one needs the typed
        // overload, and XMP is a blob rather than a string.
        using var tagged = image.Mutate(m =>
            m.Set(GValue.BlobType, "xmp-data", Encoding.UTF8.GetBytes(RightsXmp)));
        return tagged.JpegsaveBuffer(q: 85, keep: Enums.ForeignKeep.All);
    }

    /// <summary>
    /// Detail is enough to see structure without being so noisy that JPEG output is dominated
    /// by it; a flat fill would compress to almost nothing and make size assertions useless.
    /// </summary>
    private static Image BuildImage()
    {
        using var noise = Image.Gaussnoise(SourceWidth, SourceHeight, mean: 128, sigma: 30);
        using var rgb = noise.Bandjoin([noise, noise]);
        return rgb.Cast(Enums.BandFormat.Uchar).Copy(interpretation: Enums.Interpretation.Srgb);
    }

    public static CoreProductCoverCandidate Candidate(int id, int merchantId, int rank = 0) => new()
    {
        Id = id,
        CoreProductId = 4242,
        MerchantId = merchantId,
        SourceUrl = $"https://merchant{merchantId}.example.com/covers/{id}.jpg",
        SelectionRank = rank,
    };
}
