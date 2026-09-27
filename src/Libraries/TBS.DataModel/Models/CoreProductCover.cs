namespace TBS.DataModel.Models;

/// <summary>
/// The cover actually stored for a core product, and which candidate it came from.
///
/// Distinct from <see cref="CoreProductCoverCandidate"/>, which records what merchants
/// offered. Only this record can answer what we chose to host - and in particular which
/// covers were imported despite carrying copyright metadata, which the ingestion failsafe
/// makes possible when no metadata-free candidate is available.
/// </summary>
public class CoreProductCover
{
    public int      CoreProductId        { get; set; }
    public int      CoverCandidateId     { get; set; }
    public int      MerchantId           { get; set; }
    public string   SourceUrl            { get; set; } = string.Empty;

    /// <summary>
    /// True when the stored original carried EXIF/XMP/IPTC rights metadata. Set by the
    /// failsafe path; normal acquisition only stores metadata-free originals.
    /// </summary>
    public bool     HadCopyrightMetadata { get; set; }

    /// <summary>Total bytes of metadata blocks in the original, for sizing the retention policy.</summary>
    public long     MetadataBytes        { get; set; }

    public DateTime AcquiredAt           { get; set; }
    public DateTime CreatedAt            { get; set; }
    public DateTime UpdatedAt            { get; set; }
}

/// <summary>Admin projection: a stored cover joined to the display fields an operator needs.</summary>
public class CoreProductCoverView : CoreProductCover
{
    public string   ProductName          { get; set; } = string.Empty;
    public string   MerchantName         { get; set; } = string.Empty;
    public bool     TakenDown            { get; set; }
    public string?  TakenDownReason      { get; set; }
}
