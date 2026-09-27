using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models;

namespace TBS.EndToEnd.Tests.Fakes;

/// <summary>
/// In-memory stand-in for the PostgreSQL cover tables.
///
/// Reimplements the harvest rule the SQL expresses - a candidate exists for every correlated
/// merchant product that carries a non-blank image link, deduplicated on
/// (product, merchant, url) - so the journey test can run the real acquisition service
/// without a database. It does NOT substitute for the SQL itself: the CTE, the keyset paging
/// and the ON CONFLICT clause are that query's concern and remain unexercised here.
/// </summary>
internal sealed class InMemoryCoverCandidateRepository : ICoverCandidateRepository
{
    private readonly List<CoreProductCoverCandidate> _candidates = [];
    private readonly Dictionary<int, CoreProductCover> _covers = [];
    private readonly HashSet<int> _permittedMerchantIds;
    private int _nextCandidateId = 1;

    public InMemoryCoverCandidateRepository(IEnumerable<int> permittedMerchantIds) =>
        _permittedMerchantIds = [.. permittedMerchantIds];

    public IReadOnlyList<CoreProductCoverCandidate> Candidates => _candidates;
    public IReadOnlyDictionary<int, CoreProductCover> Covers => _covers;

    /// <summary>Adds a candidate as the harvest would, ignoring blanks and duplicates.</summary>
    public void Offer(int coreProductId, int merchantId, string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl)) return;

        var url = imageUrl.Trim();
        if (_candidates.Any(c => c.CoreProductId == coreProductId && c.MerchantId == merchantId && c.SourceUrl == url))
            return;

        _candidates.Add(new CoreProductCoverCandidate
        {
            Id = _nextCandidateId++,
            CoreProductId = coreProductId,
            MerchantId = merchantId,
            SourceUrl = url,
            SelectionRank = 0,
        });
    }

    public Task<IReadOnlyList<CoreProductCoverCandidate>> GetCandidatesAsync(
        int coreProductId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CoreProductCoverCandidate>>(
            [.. _candidates
                .Where(c => c.CoreProductId == coreProductId && !c.TakenDown)
                .OrderBy(c => c.SelectionRank)
                .ThenBy(c => c.Id)]);

    public Task<IReadOnlySet<int>> GetRehostingPermittedMerchantIdsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlySet<int>>(_permittedMerchantIds);

    public Task<IReadOnlyList<int>> GetNextProductIdsAsync(
        int afterCoreProductId, int limit, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<int>>(
            [.. _candidates.Select(c => c.CoreProductId)
                .Where(id => id > afterCoreProductId)
                .Distinct()
                .Order()
                .Take(limit)]);

    public Task<CoverCandidateHarvestResult> HarvestCandidatesAsync(
        long afterMerchantProductId, int limit, CancellationToken ct = default) =>
        Task.FromResult(new CoverCandidateHarvestResult(afterMerchantProductId, 0));

    public Task RecordAcquisitionAsync(CoreProductCover cover, CancellationToken ct = default)
    {
        _covers[cover.CoreProductId] = cover;
        return Task.CompletedTask;
    }

    public Task SetTakedownAsync(int candidateId, bool takenDown, string? reason, CancellationToken ct = default)
    {
        var candidate = _candidates.SingleOrDefault(c => c.Id == candidateId);
        if (candidate is not null)
        {
            candidate.TakenDown = takenDown;
            candidate.TakenDownAt = takenDown ? DateTime.UtcNow : null;
            candidate.TakenDownReason = takenDown ? reason : null;
        }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<CoreProductCoverView>> GetTakenDownAsync(
        int limit = 500, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CoreProductCoverView>>(
            [.. _candidates.Where(c => c.TakenDown).Take(limit).Select(ToView)]);

    public Task<IReadOnlyList<CoreProductCoverView>> GetCopyrightImportedAsync(
        int limit = 500, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CoreProductCoverView>>(
            [.. _covers.Values.Where(c => c.HadCopyrightMetadata).Take(limit)
                .Select(c => new CoreProductCoverView
                {
                    CoreProductId = c.CoreProductId,
                    CoverCandidateId = c.CoverCandidateId,
                    MerchantId = c.MerchantId,
                    SourceUrl = c.SourceUrl,
                    HadCopyrightMetadata = c.HadCopyrightMetadata,
                    MetadataBytes = c.MetadataBytes,
                })]);

    public Task<IReadOnlyList<CoverTakedownPending>> GetCoversPendingTakedownAsync(
        int limit = 200, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CoverTakedownPending>>(
            [.. _covers.Values
                .Where(v => _candidates.Any(c => c.Id == v.CoverCandidateId && c.TakenDown))
                .Take(limit)
                .Select(v => new CoverTakedownPending(v.CoreProductId, v.CoverCandidateId))]);

    public Task DeleteAcquisitionAsync(int coreProductId, CancellationToken ct = default)
    {
        _covers.Remove(coreProductId);
        return Task.CompletedTask;
    }

    private static CoreProductCoverView ToView(CoreProductCoverCandidate c) => new()
    {
        CoreProductId = c.CoreProductId,
        CoverCandidateId = c.Id,
        MerchantId = c.MerchantId,
        SourceUrl = c.SourceUrl,
        TakenDown = c.TakenDown,
        TakenDownReason = c.TakenDownReason,
    };
}
