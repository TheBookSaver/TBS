using TBS.DataModel.Models;

namespace TBS.Services.Images;

/// <summary>
/// Applies ADR-0028's re-hosting permission rule to a product's ranked cover candidates:
/// "where a merchant has not granted permission, its image is not stored and the product
/// falls back to an approved merchant's image for the same work".
///
/// Deliberately pure and free of I/O. This is the point where a legal constraint becomes a
/// code path, so it is one small testable function rather than a condition buried in the
/// worker loop where it can be quietly reordered or short-circuited.
/// </summary>
public static class CoverCandidateSelector
{
    /// <summary>
    /// The candidates that may legally be fetched, in preference order. Candidates whose
    /// merchant has not granted permission are dropped rather than deprioritised: a denied
    /// merchant is never a last resort.
    ///
    /// Returns empty when a product has candidates but none are permitted. That is a
    /// meaningful state - the product has a cover we are not allowed to re-host - and is
    /// distinct from having no candidates at all.
    /// </summary>
    public static IReadOnlyList<CoreProductCoverCandidate> SelectPermitted(
        IReadOnlyList<CoreProductCoverCandidate> candidates,
        IReadOnlySet<int> rehostingPermittedMerchantIds)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(rehostingPermittedMerchantIds);

        return [.. candidates
            .Where(c => rehostingPermittedMerchantIds.Contains(c.MerchantId))
            .OrderBy(c => c.SelectionRank)
            .ThenBy(c => c.Id)];
    }

    /// <summary>
    /// Distinguishes "nothing offered" from "offered but not permitted", so the two can be
    /// reported separately. Collapsing them would hide how much of the catalogue is missing
    /// covers purely for want of a merchant agreement - which is exactly the number needed
    /// to decide whether chasing that agreement is worth it.
    /// </summary>
    public static CoverAvailability Classify(
        IReadOnlyList<CoreProductCoverCandidate> candidates,
        IReadOnlySet<int> rehostingPermittedMerchantIds)
    {
        if (candidates.Count == 0)
            return CoverAvailability.NoCandidates;

        return SelectPermitted(candidates, rehostingPermittedMerchantIds).Count == 0
            ? CoverAvailability.AllCandidatesDenied
            : CoverAvailability.Available;
    }
}

public enum CoverAvailability
{
    /// <summary>No merchant offered a cover for this product.</summary>
    NoCandidates = 0,

    /// <summary>Covers exist, but no offering merchant permits re-hosting.</summary>
    AllCandidatesDenied = 1,

    /// <summary>At least one permitted candidate is available to fetch.</summary>
    Available = 2,
}
