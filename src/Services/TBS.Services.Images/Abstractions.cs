using TBS.DataModel.Models;

namespace TBS.Services.Images;

/// <summary>Downloads the bytes behind a candidate's source URL, subject to politeness pacing.</summary>
public interface ICoverImageFetcher
{
    Task<CoverFetchResult> FetchAsync(CoreProductCoverCandidate candidate, CancellationToken ct = default);
}

/// <summary>
/// Outcome of a fetch. A failure is a first-class value rather than an exception because
/// candidate fall-through is the normal path, not an exceptional one.
/// </summary>
public sealed record CoverFetchResult(bool Succeeded, byte[]? Content, string? ContentType, string? FailureReason)
{
    public static CoverFetchResult Success(byte[] content, string? contentType) =>
        new(true, content, contentType, null);

    public static CoverFetchResult Failure(string reason) => new(false, null, null, reason);
}

/// <summary>
/// Resizes and encodes one original into the requested variants and formats.
///
/// Deliberately abstract: the encoder library is not yet chosen, and the choice has
/// licensing and AVIF-support consequences that should not be made implicitly by whichever
/// package happened to get referenced first.
/// </summary>
public interface ICoverTranscoder
{
    /// <summary>
    /// Produce every (variant, format) pair for the given tier from a single decode of
    /// <paramref name="original"/>. Variants are pre-generated at ingest and never on
    /// request, per ADR-0028.
    /// </summary>
    Task<IReadOnlyList<TranscodedCover>> TranscodeAsync(
        byte[] original, CoverTier tier, CancellationToken ct = default);
}

public sealed record TranscodedCover(CoverVariant Variant, CoverFormat Format, byte[] Content);

/// <summary>
/// Persists originals and generated variants.
///
/// Originals are retained per ADR-0028: they are what make every later format and size
/// decision reversible without re-crawling merchants, including long-tail WebP promotion
/// and hot-set entry.
/// </summary>
public interface ICoverStore
{
    Task SaveOriginalAsync(int coreProductId, byte[] content, CancellationToken ct = default);

    Task SaveVariantAsync(int coreProductId, TranscodedCover cover, CancellationToken ct = default);

    Task<bool> HasOriginalAsync(int coreProductId, CancellationToken ct = default);

    /// <summary>
    /// Removes the original and every variant for a product, for takedown.
    ///
    /// This is irreversible and deliberately so: a takedown that left the original in place
    /// would not be a takedown. It also means the product must be re-crawled if the request
    /// is ever withdrawn, which is the cost of honouring it properly.
    /// </summary>
    Task DeleteAsync(int coreProductId, CancellationToken ct = default);
}
