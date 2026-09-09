using NSubstitute;
using Shouldly;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models.Merchant;
using TBS.DataModel.Models.Product;
using TBS.EndToEnd.Tests.Fakes;
using TBS.FeedEngine.Parsers;
using TBS.FeedEngine.Providers;

namespace TBS.EndToEnd.Tests;

/// <summary>
/// Walking skeleton, ingestion half: a Google Shopping XML feed is read by the
/// real <see cref="GoogleShoppingProvider"/> and lands as MerchantProduct rows.
///
/// Everything between the fixture and the assertions is production code — the
/// provider, PagedFeedReader, XmlFeedParser and FieldMappings. Only the two
/// edges are faked: where bytes come from (IFeedSource) and where configuration
/// comes from (the PostgreSQL repositories). That is the point of a walking
/// skeleton: it is evidence the parts fit together, not a mock theatre.
/// </summary>
public class FeedIngestionTests
{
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

    private static async Task<List<MerchantProduct>> IngestAsync(FakeFeedSource source)
    {
        var products = new List<MerchantProduct>();

        await foreach (var result in BuildProvider(source).FetchAndParseAsync(FeedConfiguration.Merchant()))
        {
            // A failure here is the interesting case, so surface its message
            // rather than letting a later count assertion report "expected 3,
            // got 0" and leave the reason to guesswork.
            result.IsSuccess.ShouldBeTrue(result.Error);
            products.Add(result.Value!);
        }

        return products;
    }

    [Fact]
    public async Task reads_every_item_in_the_feed()
    {
        var products = await IngestAsync(
            FakeFeedSource.FromFixtures(FeedFixtures.GoogleShoppingPage1, FeedFixtures.GoogleShoppingPage2Empty));

        products.Count.ShouldBe(3);
        products.Select(p => p.ExternalId).ShouldBe(["FIX-0001", "FIX-0002", "FIX-0003"]);
        products.ShouldAllBe(p => p.MerchantId == FeedConfiguration.MerchantId);
    }

    [Fact]
    public async Task maps_every_google_shopping_field_onto_the_product()
    {
        var products = await IngestAsync(
            FakeFeedSource.FromFixtures(FeedFixtures.GoogleShoppingPage1, FeedFixtures.GoogleShoppingPage2Empty));

        var product = products.Single(p => p.ExternalId == "FIX-0001");

        product.Title.ShouldBe("The Pragmatic Programmer");
        product.Description.ShouldBe("Your journey to mastery, 20th anniversary edition.");
        product.Link.ShouldBe("https://fixture-books.example.com/p/FIX-0001");
        product.ImageLink.ShouldBe("https://cdn.fixture-books.example.com/covers/FIX-0001.jpg");
        product.Availability.ShouldBe("in stock");
        product.Gtin.ShouldBe("9780306406157");
        product.Mpn.ShouldBe("0306406152");
        product.Brand.ShouldBe("Addison-Wesley");
        product.Condition.ShouldBe("new");
        product.IsAdult.ShouldBe(false);
        product.GoogleProductCategory.ShouldBe("Media > Books");
        product.ProductType.ShouldBe("Computing > Software Engineering");
        product.ItemGroupId.ShouldBe("PP-20TH");
    }

    /// <summary>
    /// "41.99 GBP" is one element carrying two values. Splitting it is the
    /// parser's job, and getting it wrong would silently produce a zero price.
    /// </summary>
    [Fact]
    public async Task splits_the_google_price_string_into_amount_and_currency()
    {
        var products = await IngestAsync(
            FakeFeedSource.FromFixtures(FeedFixtures.GoogleShoppingPage1, FeedFixtures.GoogleShoppingPage2Empty));

        var full = products.Single(p => p.ExternalId == "FIX-0001");
        full.Price.ShouldBe(41.99m);
        full.Currency.ShouldBe("GBP");
        full.SalePrice.ShouldBeNull();

        var discounted = products.Single(p => p.ExternalId == "FIX-0002");
        discounted.Price.ShouldBe(47.99m);
        discounted.SalePrice.ShouldBe(35.50m);
    }

    /// <summary>
    /// Books have authors and publishers; Google's schema has no field for
    /// either, so they arrive as repeated g:product_detail elements. Losing
    /// them here would lose them for the whole pipeline.
    /// </summary>
    [Fact]
    public async Task captures_book_fields_that_google_has_no_column_for()
    {
        var products = await IngestAsync(
            FakeFeedSource.FromFixtures(FeedFixtures.GoogleShoppingPage1, FeedFixtures.GoogleShoppingPage2Empty));

        var product = products.Single(p => p.ExternalId == "FIX-0001");

        product.ProductDetailJson.ShouldNotBeNull();
        product.ProductDetailJson.ShouldContain("David Thomas");
        product.ProductDetailJson.ShouldContain("Addison-Wesley Professional");

        // An item without product_detail must yield null, not "{}", so the
        // pipeline's jsonb merge can tell "no data" from "empty data".
        products.Single(p => p.ExternalId == "FIX-0003").ProductDetailJson.ShouldBeNull();
    }

    [Fact]
    public async Task leaves_optional_fields_null_rather_than_inventing_values()
    {
        var products = await IngestAsync(
            FakeFeedSource.FromFixtures(FeedFixtures.GoogleShoppingPage1, FeedFixtures.GoogleShoppingPage2Empty));

        var sparse = products.Single(p => p.ExternalId == "FIX-0003");

        sparse.Availability.ShouldBe("out of stock");
        sparse.SalePrice.ShouldBeNull();
        sparse.Mpn.ShouldBeNull();
        sparse.ItemGroupId.ShouldBeNull();

        // g:adult is absent, which is not the same as g:adult=no.
        sparse.IsAdult.ShouldBeNull();
    }

    /// <summary>
    /// Paging must advance and then stop because the feed said so. The page
    /// ceiling is set to 10 against a 2-page feed, so a reader that ignored the
    /// empty-page signal would fetch 10 times and be caught here.
    /// </summary>
    [Fact]
    public async Task pages_until_the_feed_reports_it_is_exhausted()
    {
        var source = FakeFeedSource.FromFixtures(
            FeedFixtures.GoogleShoppingPage1, FeedFixtures.GoogleShoppingPage2Empty);

        await IngestAsync(source);

        source.RequestedPages.ShouldBe([1, 2]);
    }
}
