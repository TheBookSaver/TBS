using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetVips;
using NSubstitute;
using Shouldly;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models;
using TBS.EndToEnd.Tests.Fakes;
using TBS.Services.Images;

namespace TBS.EndToEnd.Tests;

/// <summary>
/// Walking skeleton for cover acquisition: candidate selection, the re-hosting permission
/// gate, the copyright ingestion policy and its failsafe, transcoding to the ADR-0028 variant
/// ladder, storage on disk, and takedown removal.
///
/// Only the I/O edges are faked - the database and the HTTP fetch. The transcoder and the
/// store are the real ones, so these tests encode real JPEGs with libvips and write real
/// files to a temporary directory. A policy that is only true of a stub would not be worth
/// asserting; the metadata policy in particular can only be verified against encoded bytes.
/// </summary>
public sealed class CoverAcquisitionTests : IDisposable
{
    private const int CoreProductId = 4242;
    private const int PermittedMerchant = 1;
    private const int DeniedMerchant = 2;

    private readonly string _storageRoot =
        Path.Combine(Path.GetTempPath(), "tbs-cover-tests", Guid.NewGuid().ToString("N"));

    private readonly ICoverCandidateRepository _repository = Substitute.For<ICoverCandidateRepository>();
    private readonly ICoverImageFetcher _fetcher = Substitute.For<ICoverImageFetcher>();
    private readonly FileSystemCoverStore _store;
    private readonly CoverAcquisitionService _service;

    public CoverAcquisitionTests()
    {
        var options = Options.Create(new ImagesOptions { StorageRoot = _storageRoot, JpegQuality = 82 });

        _store = new FileSystemCoverStore(options);

        _service = new CoverAcquisitionService(
            _repository,
            _fetcher,
            new VipsCoverMetadataInspector(),
            new VipsCoverTranscoder(options),
            _store,
            NullLogger<CoverAcquisitionService>.Instance);
    }

    public void Dispose()
    {
        if (Directory.Exists(_storageRoot))
            Directory.Delete(_storageRoot, recursive: true);
    }

    private void GivenCandidates(params CoreProductCoverCandidate[] candidates) =>
        _repository.GetCandidatesAsync(CoreProductId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CoreProductCoverCandidate>>(candidates));

    private void GivenFetch(int candidateId, byte[] content) =>
        _fetcher.FetchAsync(Arg.Is<CoreProductCoverCandidate>(c => c.Id == candidateId), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CoverFetchResult.Success(content, "image/jpeg")));

    private string[] StoredVariants() =>
        Directory.Exists(_storageRoot)
            ? Directory.GetFiles(_storageRoot, "*.jpg", SearchOption.AllDirectories)
            : [];

    /// <summary>
    /// Finds a stored variant by its filename suffix, e.g. "00001092-d.jpg" for detail.
    /// Files are named {id:x8}-{d|c|t}.{ext} with no per-product directory.
    /// </summary>
    private static string VariantPath(string[] files, CoverVariant variant) =>
        files.Single(f => Path.GetFileNameWithoutExtension(f).EndsWith($"-{variant.Suffix}"));

    /// <summary>
    /// Loads from bytes rather than by path. libvips maps files lazily, so NewFromFile keeps
    /// a handle open and the temp directory cannot be deleted during teardown on Windows.
    /// </summary>
    private static Image LoadVariant(string path) =>
        Image.NewFromBuffer(File.ReadAllBytes(path));

    [Fact]
    public async Task Stores_original_and_the_full_variant_ladder()
    {
        GivenCandidates(CoverFixtures.Candidate(10, PermittedMerchant));
        GivenFetch(10, CoverFixtures.CleanCover());

        var outcome = await _service.AcquireAsync(CoreProductId, new HashSet<int> { PermittedMerchant });

        outcome.ShouldBe(CoverAcquisitionOutcome.Stored);
        (await _store.HasOriginalAsync(CoreProductId)).ShouldBeTrue();

        var variants = StoredVariants();

        // Named {id:x8}-{suffix}, all three in one shard directory rather than a directory
        // per product - see FileSystemCoverStore for why.
        variants.Select(f => Path.GetFileNameWithoutExtension(f))
            .OrderBy(n => n)
            .ShouldBe([$"{CoreProductId:x8}-c", $"{CoreProductId:x8}-d", $"{CoreProductId:x8}-t"]);

        // Dimensions come from ADR-0028's confirmed ladder. Height is the binding constraint
        // for a 2:3 source, so widths follow from it.
        AssertVariantSize(VariantPath(variants, CoverVariant.Detail), 400, 600);
        AssertVariantSize(VariantPath(variants, CoverVariant.Card), 200, 300);
        AssertVariantSize(VariantPath(variants, CoverVariant.Thumb), 100, 150);
    }

    private static void AssertVariantSize(string path, int maxWidth, int maxHeight)
    {
        using var image = LoadVariant(path);
        image.Width.ShouldBeLessThanOrEqualTo(maxWidth);
        image.Height.ShouldBeLessThanOrEqualTo(maxHeight);
        // Never upscaled and never degenerate.
        image.Height.ShouldBeGreaterThan(maxHeight / 2);
    }

    [Fact]
    public async Task Keeps_metadata_on_detail_only_and_never_touches_the_original()
    {
        // Reaches storage via the failsafe, which is the only path that stores a
        // copyright-bearing original - and therefore the only way to test retention at all.
        GivenCandidates(CoverFixtures.Candidate(10, PermittedMerchant));
        GivenFetch(10, CoverFixtures.CopyrightedCover());

        var outcome = await _service.AcquireAsync(CoreProductId, new HashSet<int> { PermittedMerchant });

        outcome.ShouldBe(CoverAcquisitionOutcome.StoredUnderCopyrightFailsafe);

        var variants = StoredVariants();

        using (var detail = LoadVariant(VariantPath(variants, CoverVariant.Detail)))
            detail.Contains("xmp-data").ShouldBeTrue("detail retains rights metadata");

        using (var card = LoadVariant(VariantPath(variants, CoverVariant.Card)))
            card.Contains("xmp-data").ShouldBeFalse("card is stripped");

        using (var thumb = LoadVariant(VariantPath(variants, CoverVariant.Thumb)))
            thumb.Contains("xmp-data").ShouldBeFalse("thumb is stripped");

        // The original is the archive ADR-0028 depends on: stored byte-for-byte as fetched,
        // named {id:x8} with no extension and no variant suffix.
        var original = Directory.GetFiles(_storageRoot, "*", SearchOption.AllDirectories)
            .Single(f => Path.GetFileName(f) == $"{CoreProductId:x8}");

        (await File.ReadAllBytesAsync(original)).ShouldBe(CoverFixtures.CopyrightedCover());
    }

    [Fact]
    public async Task Skips_candidates_whose_merchant_denies_rehosting()
    {
        GivenCandidates(
            CoverFixtures.Candidate(10, DeniedMerchant, rank: 0),
            CoverFixtures.Candidate(11, PermittedMerchant, rank: 1));

        GivenFetch(11, CoverFixtures.CleanCover());

        var outcome = await _service.AcquireAsync(CoreProductId, new HashSet<int> { PermittedMerchant });

        outcome.ShouldBe(CoverAcquisitionOutcome.Stored);

        // The denied merchant must never be contacted at all - a denied merchant is not a
        // last resort, it is excluded.
        await _fetcher.DidNotReceive().FetchAsync(
            Arg.Is<CoreProductCoverCandidate>(c => c.MerchantId == DeniedMerchant),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Returns_denied_when_no_permitted_merchant_offers_a_cover()
    {
        GivenCandidates(CoverFixtures.Candidate(10, DeniedMerchant));

        var outcome = await _service.AcquireAsync(CoreProductId, new HashSet<int>());

        outcome.ShouldBe(CoverAcquisitionOutcome.AllCandidatesDenied);
        (await _store.HasOriginalAsync(CoreProductId)).ShouldBeFalse();
    }

    [Fact]
    public async Task Prefers_a_metadata_free_cover_over_a_higher_ranked_copyrighted_one()
    {
        GivenCandidates(
            CoverFixtures.Candidate(10, PermittedMerchant, rank: 0),  // copyrighted, ranked first
            CoverFixtures.Candidate(11, PermittedMerchant, rank: 1)); // clean, ranked second

        GivenFetch(10, CoverFixtures.CopyrightedCover());
        GivenFetch(11, CoverFixtures.CleanCover());

        var outcome = await _service.AcquireAsync(CoreProductId, new HashSet<int> { PermittedMerchant });

        outcome.ShouldBe(CoverAcquisitionOutcome.Stored);

        await _repository.Received(1).RecordAcquisitionAsync(
            Arg.Is<CoreProductCover>(c => c.CoverCandidateId == 11 && !c.HadCopyrightMetadata),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Failsafe_imports_a_copyrighted_cover_when_nothing_clean_exists()
    {
        GivenCandidates(CoverFixtures.Candidate(10, PermittedMerchant));
        GivenFetch(10, CoverFixtures.CopyrightedCover());

        var outcome = await _service.AcquireAsync(CoreProductId, new HashSet<int> { PermittedMerchant });

        outcome.ShouldBe(CoverAcquisitionOutcome.StoredUnderCopyrightFailsafe);

        // Auditability is the point of the failsafe: the import must be recorded as
        // copyright-bearing so the admin panel can surface it.
        await _repository.Received(1).RecordAcquisitionAsync(
            Arg.Is<CoreProductCover>(c => c.HadCopyrightMetadata && c.MetadataBytes > 0),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Takedown_removes_the_original_and_every_variant()
    {
        GivenCandidates(CoverFixtures.Candidate(10, PermittedMerchant));
        GivenFetch(10, CoverFixtures.CleanCover());

        await _service.AcquireAsync(CoreProductId, new HashSet<int> { PermittedMerchant });
        StoredVariants().Length.ShouldBe(3);

        _repository.GetCoversPendingTakedownAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CoverTakedownPending>>(
                [new CoverTakedownPending(CoreProductId, 10)]));

        var reconciler = new CoverTakedownReconciler(
            _repository, _store, NullLogger<CoverTakedownReconciler>.Instance);

        var removed = await reconciler.ReconcileAsync(limit: 10);

        removed.ShouldBe(1);
        StoredVariants().ShouldBeEmpty();
        (await _store.HasOriginalAsync(CoreProductId)).ShouldBeFalse();

        await _repository.Received(1).DeleteAcquisitionAsync(CoreProductId, Arg.Any<CancellationToken>());
    }
}
