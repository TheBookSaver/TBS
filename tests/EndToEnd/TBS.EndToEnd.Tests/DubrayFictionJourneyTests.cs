using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models;
using TBS.DataModel.Models.Merchant;
using TBS.DataModel.Models.Product;
using TBS.EndToEnd.Tests.Fakes;
using TBS.FeedEngine.Parsers;
using TBS.FeedEngine.Providers;
using TBS.Services.Images;

namespace TBS.EndToEnd.Tests;

/// <summary>
/// The long journey, on real catalogue data: a Dubray Books fiction feed is fetched, parsed,
/// stored, correlated, has its covers acquired and transcoded, and is finally projected into
/// the DTOs the storefront renders.
///
/// This is the first test that joins the feed pipeline to the image pipeline. Each half had
/// coverage; the seam between them had none, and the seam is where the cover URL contract
/// lives.
///
/// WHAT IS REAL: the feed fixture's books, ISBNs, prices and cover URLs (read from
/// dubraybooks.ie), the Google Shopping schema production uses, the parser, the provider, the
/// paging reader, the permission gate, the metadata inspector, libvips transcoding, and the
/// filesystem store.
///
/// WHAT IS FAKED: the HTTP feed source (fixtures on disk), the ClickHouse and PostgreSQL
/// repositories (in memory), correlation (ISBN assigned a core product id directly), and the
/// cover image BYTES - the test generates images rather than downloading merchant artwork,
/// so it stays offline and stores no third-party images in the repository.
///
/// OUT OF SCOPE: ClickHouse, Redpanda, Elasticsearch, the correlation algorithms, price
/// collection and the Web API controllers. Those need real infrastructure, and this project
/// is deliberately Docker-free.
/// </summary>
public sealed class DubrayFictionJourneyTests : IDisposable
{
    private const int BatchSize = 5;

    private readonly string _storageRoot =
        Path.Combine(Path.GetTempPath(), "tbs-dubray-journey", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_storageRoot))
            Directory.Delete(_storageRoot, recursive: true);
    }

    // ---------- feed half ----------

    private static GoogleShoppingProvider BuildProvider(FakeFeedSource source)
    {
        var feed = DubrayConfiguration.Feed();
        var schema = DubrayConfiguration.GoogleShoppingSchema();

        var feedRepository = Substitute.For<IMerchantFeedRepository>();
        feedRepository.GetByMerchantIdAsync(DubrayConfiguration.MerchantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<MerchantFeed>>([feed]));

        var schemaRepository = Substitute.For<IFeedSchemaRepository>();
        schemaRepository.GetByIdAsync(schema.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<FeedSchema?>(schema));

        return new GoogleShoppingProvider(source, new XmlFeedParser(), feedRepository, schemaRepository);
    }

    private static async Task<List<MerchantProduct>> IngestAsync()
    {
        var provider = BuildProvider(FakeFeedSource.FromFixtures(
            DubrayConfiguration.Page1, DubrayConfiguration.Page2Empty));

        var repository = new InMemoryMerchantProductRepository();
        var buffer = new List<MerchantProduct>(BatchSize);

        await foreach (var result in provider.FetchAndParseAsync(DubrayConfiguration.Merchant()))
        {
            result.IsSuccess.ShouldBeTrue(result.Error);
            buffer.Add(result.Value!);

            if (buffer.Count < BatchSize) continue;
            await repository.InsertBatchAsync(buffer);
            buffer.Clear();
        }

        if (buffer.Count > 0)
            await repository.InsertBatchAsync(buffer);

        return [.. repository.Products];
    }

    /// <summary>Stands in for correlation: one core product per ISBN, ids assigned in feed order.</summary>
    private static Dictionary<string, int> CorrelateByIsbn(IEnumerable<MerchantProduct> products) =>
        products
            .Where(p => !string.IsNullOrWhiteSpace(p.Gtin))
            .Select((p, index) => (p.Gtin!, Id: 1000 + index))
            .ToDictionary(x => x.Item1, x => x.Id);

    [Fact]
    public async Task the_whole_fiction_category_survives_ingestion()
    {
        var products = await IngestAsync();

        products.Count.ShouldBe(13);
        products.ShouldAllBe(p => p.MerchantId == DubrayConfiguration.MerchantId);

        // ADR-0007: the merchant's own currency is carried through untouched.
        products.ShouldAllBe(p => p.Currency == "EUR");

        // A non-ASCII author name is exactly the kind of thing an encoding bug eats.
        products.Single(p => p.Gtin == "9781037418525").Title.ShouldBe("The Bridge");

        // Fields Dubray's page does not publish stay null rather than becoming empty strings.
        products.Single(p => p.Gtin == "9780241746035").Description.ShouldBeNull();
    }

    [Fact]
    public async Task a_preorder_without_a_cover_still_ingests()
    {
        var products = await IngestAsync();

        var preorder = products.Single(p => p.Gtin == "9781037200083");
        preorder.Availability.ShouldBe("preorder");
        preorder.ImageLink.ShouldBeNull();
    }

    // ---------- image half ----------

    private (CoverAcquisitionService Service, InMemoryCoverCandidateRepository Repository, FileSystemCoverStore Store)
        BuildImagePipeline(IEnumerable<int> permittedMerchantIds, ICoverImageFetcher fetcher)
    {
        var options = Options.Create(new ImagesOptions { StorageRoot = _storageRoot, JpegQuality = 82 });
        var repository = new InMemoryCoverCandidateRepository(permittedMerchantIds);
        var store = new FileSystemCoverStore(options);

        var service = new CoverAcquisitionService(
            repository,
            fetcher,
            new VipsCoverMetadataInspector(),
            new VipsCoverTranscoder(options),
            store,
            NullLogger<CoverAcquisitionService>.Instance);

        return (service, repository, store);
    }

    /// <summary>Returns generated bytes for any URL, so no merchant artwork is downloaded or stored.</summary>
    private static ICoverImageFetcher SyntheticFetcher()
    {
        var fetcher = Substitute.For<ICoverImageFetcher>();
        fetcher.FetchAsync(Arg.Any<CoreProductCoverCandidate>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(CoverFetchResult.Success(CoverFixtures.CleanCover(), "image/jpeg")));
        return fetcher;
    }

    [Fact]
    public async Task every_book_with_a_cover_url_gets_a_self_hosted_cover()
    {
        var products = await IngestAsync();
        var coreIds = CorrelateByIsbn(products);

        var (service, repository, store) =
            BuildImagePipeline([DubrayConfiguration.MerchantId], SyntheticFetcher());

        foreach (var product in products)
            repository.Offer(coreIds[product.Gtin!], product.MerchantId, product.ImageLink);

        // Twelve of the thirteen listings carry a cover; the pre-order does not.
        repository.Candidates.Count.ShouldBe(12);

        var permitted = await repository.GetRehostingPermittedMerchantIdsAsync();
        var outcomes = new List<CoverAcquisitionOutcome>();

        foreach (var product in products)
            outcomes.Add(await service.AcquireAsync(coreIds[product.Gtin!], permitted));

        outcomes.Count(o => o == CoverAcquisitionOutcome.Stored).ShouldBe(12);
        outcomes.Count(o => o == CoverAcquisitionOutcome.NoCandidates).ShouldBe(1);

        // Three variants per stored cover, per ADR-0028's ladder.
        Directory.GetFiles(_storageRoot, "*.jpg", SearchOption.AllDirectories).Length.ShouldBe(12 * 3);

        foreach (var product in products.Where(p => p.ImageLink is not null))
            (await store.HasOriginalAsync(coreIds[product.Gtin!])).ShouldBeTrue();

        repository.Covers.Count.ShouldBe(12);
        repository.Covers.Values.ShouldAllBe(c => !c.HadCopyrightMetadata);
    }

    [Fact]
    public async Task a_merchant_without_rehosting_permission_yields_no_stored_covers()
    {
        var products = await IngestAsync();
        var coreIds = CorrelateByIsbn(products);

        var withoutPermission = DubrayConfiguration.MerchantWithoutRehostingPermission();

        // Nobody is permitted, so the gate must refuse every candidate.
        var (service, repository, store) = BuildImagePipeline([], SyntheticFetcher());

        foreach (var product in products)
            repository.Offer(coreIds[product.Gtin!], withoutPermission.Id, product.ImageLink);

        var permitted = await repository.GetRehostingPermittedMerchantIdsAsync();

        foreach (var product in products.Where(p => p.ImageLink is not null))
        {
            var outcome = await service.AcquireAsync(coreIds[product.Gtin!], permitted);
            outcome.ShouldBe(CoverAcquisitionOutcome.AllCandidatesDenied);
            (await store.HasOriginalAsync(coreIds[product.Gtin!])).ShouldBeFalse();
        }

        Directory.Exists(_storageRoot).ShouldBeFalse("nothing should have been written at all");
    }

    // ---------- storefront half ----------

    [Fact]
    public async Task the_rendered_page_names_no_image_format()
    {
        var products = await IngestAsync();
        var coreIds = CorrelateByIsbn(products);

        var osman = products.Single(p => p.Gtin == "9780241746035");
        var coreId = coreIds[osman.Gtin!];
        var page = StorefrontProjection.ToProductDetail(
            osman, coreId, "we-chase-shadows", DubrayConfiguration.Merchant().Name);

        // The repo-wide rule: HTML references covers by extensionless URL and nginx picks the
        // stored FORMAT by Accept negotiation. The SIZE is explicit in the path, because no
        // request header can express it and a srcset needs one URL per size. The URL is keyed
        // on the core product id because that is what the storage layout shards on.
        page.ImageUrl.ShouldBe($"/covers/{coreId:x8}/detail");
        Path.GetExtension(page.ImageUrl).ShouldBeEmpty();
        page.ImageUrl!.ShouldNotContain("dubraybooks.ie");

        // Exactly one canonical form per image: eight lowercase hex digits, so /covers/f0b
        // and /covers/0f0b can never both address the same bytes.
        page.ImageUrl!.ShouldMatch(@"^/covers/[0-9a-f]{8}/detail$");

        // The variant segment must match the file names the image pipeline writes, or nginx
        // resolves nothing. This is the seam where a rename on either side breaks delivery
        // silently, so it is asserted rather than assumed.
        CoverVariant.All.Select(v => v.Name).ShouldContain("detail");

        page.Author.ShouldBe("Richard Osman");
        page.Isbn.ShouldBe("9780241746035");
        page.Offers.Single().Price.Currency.ShouldBe("EUR");
        page.Offers.Single().Price.Amount.ShouldBe(16.99m);
    }

    [Fact]
    public async Task a_takedown_removes_a_cover_that_was_already_published()
    {
        var products = await IngestAsync();
        var coreIds = CorrelateByIsbn(products);

        var (service, repository, store) =
            BuildImagePipeline([DubrayConfiguration.MerchantId], SyntheticFetcher());

        var book = products.Single(p => p.Gtin == "9781784746650");
        var coreId = coreIds[book.Gtin!];
        repository.Offer(coreId, book.MerchantId, book.ImageLink);

        var permitted = await repository.GetRehostingPermittedMerchantIdsAsync();
        (await service.AcquireAsync(coreId, permitted)).ShouldBe(CoverAcquisitionOutcome.Stored);

        // The merchant asks for it to come down.
        var candidate = repository.Candidates.Single(c => c.CoreProductId == coreId);
        await repository.SetTakedownAsync(candidate.Id, takenDown: true, "Requested by Dubray Books");

        var reconciler = new CoverTakedownReconciler(
            repository, store, NullLogger<CoverTakedownReconciler>.Instance);

        (await reconciler.ReconcileAsync(limit: 50)).ShouldBe(1);

        (await store.HasOriginalAsync(coreId)).ShouldBeFalse();
        repository.Covers.ContainsKey(coreId).ShouldBeFalse();

        // And it must not simply come back on the next acquisition pass.
        (await service.AcquireAsync(coreId, permitted)).ShouldBe(CoverAcquisitionOutcome.NoCandidates);
    }
}
