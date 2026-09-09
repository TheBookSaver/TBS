using NSubstitute;
using Shouldly;
using TBS.DataAccess.ClickHouse;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models.Merchant;
using TBS.DataModel.Models.Product;
using TBS.EndToEnd.Tests.Fakes;
using TBS.FeedEngine.Parsers;
using TBS.FeedEngine.Providers;

namespace TBS.EndToEnd.Tests;

/// <summary>
/// Walking skeleton, storage half: what the provider yields is batched and
/// handed to the ClickHouse <see cref="IMerchantProductRepository"/> contract.
///
/// This mirrors what TBS.Services.MerchantFeed's Worker does between reading a
/// feed and persisting it, so a change to the storage contract that the worker
/// would violate fails here first.
/// </summary>
public class FeedStorageTests
{
    private const int BatchSize = 2;

    private static GoogleShoppingProvider BuildProvider(FakeFeedSource source)
    {
        var feed = FeedConfiguration.PagedGoogleShoppingFeed();
        var schema = FeedConfiguration.GoogleShoppingSchema();

        var feedRepository = Substitute.For<IMerchantFeedRepository>();
        feedRepository.GetByMerchantIdAsync(FeedConfiguration.MerchantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<MerchantFeed>>([feed]));

        var schemaRepository = Substitute.For<IFeedSchemaRepository>();
        schemaRepository.GetByIdAsync(schema.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<FeedSchema?>(schema));

        return new GoogleShoppingProvider(source, new XmlFeedParser(), feedRepository, schemaRepository);
    }

    /// <summary>
    /// Buffer-and-flush, the same shape the ingestion worker uses: accumulate
    /// until the batch is full, then flush the remainder at the end.
    /// </summary>
    private static async Task<InMemoryMerchantProductRepository> IngestAndStoreAsync()
    {
        var repository = new InMemoryMerchantProductRepository();
        var provider = BuildProvider(FakeFeedSource.FromFixtures(
            FeedFixtures.GoogleShoppingPage1, FeedFixtures.GoogleShoppingPage2Empty));

        var buffer = new List<MerchantProduct>(BatchSize);

        await foreach (var result in provider.FetchAndParseAsync(FeedConfiguration.Merchant()))
        {
            result.IsSuccess.ShouldBeTrue(result.Error);
            buffer.Add(result.Value!);

            if (buffer.Count < BatchSize)
                continue;

            await repository.InsertBatchAsync(buffer);
            buffer.Clear();
        }

        if (buffer.Count > 0)
            await repository.InsertBatchAsync(buffer);

        return repository;
    }

    [Fact]
    public async Task every_product_read_from_the_feed_reaches_storage()
    {
        var repository = await IngestAndStoreAsync();

        repository.Products.Count.ShouldBe(3);
        repository.Products.Select(p => p.ExternalId).ShouldBe(["FIX-0001", "FIX-0002", "FIX-0003"]);
    }

    /// <summary>
    /// A trailing partial batch is the case that gets dropped when a flush is
    /// forgotten, and with three items and a batch size of two there is always
    /// one left over.
    /// </summary>
    [Fact]
    public async Task flushes_the_final_partial_batch()
    {
        var repository = await IngestAndStoreAsync();

        repository.Batches.Count.ShouldBe(2);
        repository.Batches[0].Count.ShouldBe(2);
        repository.Batches[1].Count.ShouldBe(1);
    }

    /// <summary>
    /// merchant_id and external_id are the ReplacingMergeTree key. If either
    /// arrived empty, re-ingesting would accumulate duplicate rows instead of
    /// collapsing them.
    /// </summary>
    [Fact]
    public async Task stores_the_deduplication_key_on_every_row()
    {
        var repository = await IngestAndStoreAsync();

        repository.Products.ShouldAllBe(p => p.MerchantId == FeedConfiguration.MerchantId);
        repository.Products.ShouldAllBe(p => !string.IsNullOrWhiteSpace(p.ExternalId));
    }

    [Fact]
    public async Task stamps_every_row_with_an_ingestion_time()
    {
        var before = DateTime.UtcNow;
        var repository = await IngestAndStoreAsync();
        var after = DateTime.UtcNow;

        repository.Products.ShouldAllBe(p => p.IngestedAt >= before && p.IngestedAt <= after);
    }

    /// <summary>
    /// The ingestion loop reuses one buffer and clears it after each flush, so
    /// a repository that stored the caller's collection by reference would end
    /// up holding empty batches. Asserted explicitly because the symptom —
    /// silent data loss — looks nothing like its cause.
    /// </summary>
    [Fact]
    public async Task retains_each_batch_independently_of_the_callers_buffer()
    {
        var repository = await IngestAndStoreAsync();

        repository.Batches.ShouldAllBe(batch => batch.Count > 0);
    }

    [Fact]
    public async Task can_read_back_what_it_stored_for_the_merchant()
    {
        var repository = await IngestAndStoreAsync();

        var stored = await repository.GetByMerchantIdAsync(FeedConfiguration.MerchantId);

        stored.Count.ShouldBe(3);
        (await repository.GetByMerchantIdAsync(merchantId: 999)).ShouldBeEmpty();
    }
}
