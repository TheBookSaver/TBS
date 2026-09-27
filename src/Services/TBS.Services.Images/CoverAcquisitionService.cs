using Microsoft.Extensions.Logging;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models;

namespace TBS.Services.Images;

/// <summary>
/// Acquires one product's cover: pick the best permitted candidate, fetch it, transcode the
/// ladder, store original and variants.
///
/// Candidates are tried in rank order until one succeeds. That fall-through is the whole
/// reason ADR-0028 replaced the single cover_image_url column - a merchant URL that 404s or
/// a merchant that denies permission must not leave the product coverless when another
/// merchant offered the same jacket.
/// </summary>
public sealed class CoverAcquisitionService(
    ICoverCandidateRepository candidates,
    ICoverImageFetcher fetcher,
    ICoverMetadataInspector inspector,
    ICoverTranscoder transcoder,
    ICoverStore store,
    ILogger<CoverAcquisitionService> logger)
{
    public async Task<CoverAcquisitionOutcome> AcquireAsync(
        int coreProductId,
        IReadOnlySet<int> permittedMerchantIds,
        CoverTier tier = CoverTier.LongTail,
        CancellationToken ct = default)
    {
        // ADR-0028 has no periodic re-fetch: once the bytes are stored, a merchant URL
        // rotting is no longer our problem, which was the point of storing them.
        if (await store.HasOriginalAsync(coreProductId, ct).ConfigureAwait(false))
        {
            // Logged because this is the overwhelmingly common outcome on a re-scan, and an
            // unlogged early return makes a healthy idle cycle indistinguishable from a
            // broken one - every product reports "0 stored" with no reason given.
            logger.LogDebug(
                "Cover for core product {CoreProductId} is already stored; skipping", coreProductId);

            return CoverAcquisitionOutcome.AlreadyStored;
        }

        var all = await candidates.GetCandidatesAsync(coreProductId, ct).ConfigureAwait(false);

        var availability = CoverCandidateSelector.Classify(all, permittedMerchantIds);
        if (availability != CoverAvailability.Available)
        {
            logger.LogDebug(
                "No usable cover for core product {CoreProductId}: {Availability}",
                coreProductId, availability);

            return availability == CoverAvailability.NoCandidates
                ? CoverAcquisitionOutcome.NoCandidates
                : CoverAcquisitionOutcome.AllCandidatesDenied;
        }

        var rejectedForCopyright = false;
        var permitted = CoverCandidateSelector.SelectPermitted(all, permittedMerchantIds);

        // First pass: metadata-free originals only. Ingestion policy prefers covers carrying
        // no Copyright Management Information, so that none is ever subsequently stripped.
        var outcome = await TryAcquireAsync(
            coreProductId, permitted, tier, allowCopyright: false, ct).ConfigureAwait(false);

        if (outcome.Stored)
            return CoverAcquisitionOutcome.Stored;

        rejectedForCopyright = outcome.SawCopyrightCandidate;

        // Failsafe second pass: a product with no cover at all is worse than a product whose
        // cover carries rights metadata, so when nothing clean was found the policy relaxes.
        // These acquisitions are recorded with had_copyright_metadata = true and are listed
        // in the admin panel, because importing them is a decision someone may need to revisit
        // - and because the takedown path exists precisely for this case.
        if (rejectedForCopyright)
        {
            var fallback = await TryAcquireAsync(
                coreProductId, permitted, tier, allowCopyright: true, ct).ConfigureAwait(false);

            if (fallback.Stored)
            {
                logger.LogInformation(
                    "Stored cover for core product {CoreProductId} under the copyright failsafe: " +
                    "no metadata-free candidate was available",
                    coreProductId);

                return CoverAcquisitionOutcome.StoredUnderCopyrightFailsafe;
            }
        }

        // Distinguished from a plain failure so the cost of the copyright-metadata policy -
        // covers we could have hosted but declined to - stays visible rather than hiding
        // inside a generic failure count.
        return rejectedForCopyright
            ? CoverAcquisitionOutcome.AllCandidatesRejectedForCopyright
            : CoverAcquisitionOutcome.AllCandidatesFailed;
    }

    private async Task<(bool Stored, bool SawCopyrightCandidate)> TryAcquireAsync(
        int coreProductId,
        IReadOnlyList<CoreProductCoverCandidate> permitted,
        CoverTier tier,
        bool allowCopyright,
        CancellationToken ct)
    {
        var sawCopyright = false;

        foreach (var candidate in permitted)
        {
            ct.ThrowIfCancellationRequested();

            var fetched = await fetcher.FetchAsync(candidate, ct).ConfigureAwait(false);
            if (!fetched.Succeeded)
            {
                logger.LogDebug(
                    "Cover candidate {CandidateId} for core product {CoreProductId} failed: {Reason}",
                    candidate.Id, coreProductId, fetched.FailureReason);
                continue;
            }

            var metadata = inspector.Inspect(fetched.Content!);
            if (metadata is null)
            {
                logger.LogDebug(
                    "Cover candidate {CandidateId} for core product {CoreProductId} is not a readable image",
                    candidate.Id, coreProductId);
                continue;
            }

            if (metadata.HasCopyrightField)
            {
                sawCopyright = true;
                if (!allowCopyright)
                {
                    logger.LogDebug(
                        "Cover candidate {CandidateId} for core product {CoreProductId} deferred: " +
                        "carries copyright metadata (exif={Exif}, xmp={Xmp}, iptc={Iptc}, provenance={Prov})",
                        candidate.Id, coreProductId, metadata.HasExifCopyright,
                        metadata.HasXmpRights, metadata.HasIptc, metadata.HasProvenance);
                    continue;
                }
            }

            await StoreAsync(coreProductId, fetched.Content!, tier, ct).ConfigureAwait(false);

            await candidates.RecordAcquisitionAsync(new CoreProductCover
            {
                CoreProductId = coreProductId,
                CoverCandidateId = candidate.Id,
                MerchantId = candidate.MerchantId,
                SourceUrl = candidate.SourceUrl,
                HadCopyrightMetadata = metadata.HasCopyrightField,
                MetadataBytes = metadata.MetadataBytes,
            }, ct).ConfigureAwait(false);

            logger.LogInformation(
                "Stored cover for core product {CoreProductId} from merchant {MerchantId}",
                coreProductId, candidate.MerchantId);

            return (true, sawCopyright);
        }

        return (false, sawCopyright);
    }

    private async Task StoreAsync(int coreProductId, byte[] original, CoverTier tier, CancellationToken ct)
    {
        var variants = await transcoder.TranscodeAsync(original, tier, ct).ConfigureAwait(false);

        // Original first. It is what makes every later format or size decision reversible
        // without re-crawling, so losing it to a crash mid-write is the expensive outcome.
        await store.SaveOriginalAsync(coreProductId, original, ct).ConfigureAwait(false);

        foreach (var variant in variants)
            await store.SaveVariantAsync(coreProductId, variant, ct).ConfigureAwait(false);
    }
}

public enum CoverAcquisitionOutcome
{
    Stored = 0,
    AlreadyStored = 1,
    NoCandidates = 2,
    AllCandidatesDenied = 3,
    AllCandidatesFailed = 4,

    /// <summary>
    /// Every permitted candidate carried copyright metadata and was declined by ingestion
    /// policy. The product has a cover available that we chose not to host.
    /// </summary>
    AllCandidatesRejectedForCopyright = 5,

    /// <summary>
    /// Stored under the failsafe: no metadata-free candidate was available, so a
    /// copyright-bearing original was imported rather than leaving the product coverless.
    /// Recorded in core_product_covers and surfaced in the admin panel.
    /// </summary>
    StoredUnderCopyrightFailsafe = 6,
}
