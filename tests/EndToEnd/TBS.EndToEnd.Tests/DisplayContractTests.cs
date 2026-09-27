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
/// Walking skeleton, display half: a product read from the feed is expressible
/// as the TBS.Web.Contracts DTOs that TBS.Web.Site renders.
///
/// This closes the loop the request asked for — feed in, web-shaped output —
/// without standing up Elasticsearch, ClickHouse or a browser. It asserts the
/// contract, not the controllers.
/// </summary>
public class DisplayContractTests
{
    private const int CoreProductId = 5001;
    private const string Slug = "the-pragmatic-programmer";
    private const string MerchantName = "Fixture Books";

    private static async Task<MerchantProduct> IngestFirstProductAsync()
    {
        var feed = FeedConfiguration.PagedGoogleShoppingFeed();
        var schema = FeedConfiguration.GoogleShoppingSchema();

        var feedRepository = Substitute.For<IMerchantFeedRepository>();
        feedRepository.GetByMerchantIdAsync(FeedConfiguration.MerchantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<MerchantFeed>>([feed]));

        var schemaRepository = Substitute.For<IFeedSchemaRepository>();
        schemaRepository.GetByIdAsync(schema.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<FeedSchema?>(schema));

        var provider = new GoogleShoppingProvider(
            FakeFeedSource.FromFixtures(FeedFixtures.GoogleShoppingPage1, FeedFixtures.GoogleShoppingPage2Empty),
            new XmlFeedParser(), feedRepository, schemaRepository);

        var products = new List<MerchantProduct>();
        await foreach (var result in provider.FetchAndParseAsync(FeedConfiguration.Merchant()))
        {
            result.IsSuccess.ShouldBeTrue(result.Error);
            products.Add(result.Value!);
        }

        return products.Single(p => p.ExternalId == "FIX-0001");
    }

    [Fact]
    public async Task a_product_page_carries_the_book_a_visitor_came_to_see()
    {
        var product = await IngestFirstProductAsync();

        var page = StorefrontProjection.ToProductDetail(product, CoreProductId, Slug, MerchantName);

        page.Title.ShouldBe("The Pragmatic Programmer");
        page.Isbn.ShouldBe("9780306406157");
        page.Description.ShouldBe("Your journey to mastery, 20th anniversary edition.");
        page.CanonicalPath.ShouldBe("/book/the-pragmatic-programmer-5001");
    }

    /// <summary>
    /// Author and publisher survive the trip from repeated g:product_detail
    /// elements to the fields the page actually renders. Google's feed schema
    /// has no column for either, so this is where they would quietly vanish.
    /// </summary>
    [Fact]
    public async Task author_and_publisher_survive_from_the_feed_to_the_page()
    {
        var product = await IngestFirstProductAsync();

        var page = StorefrontProjection.ToProductDetail(product, CoreProductId, Slug, MerchantName);

        page.Author.ShouldBe("David Thomas");
        page.Publisher.ShouldBe("Addison-Wesley Professional");
    }

    /// <summary>
    /// ADR-0028: HTML never names a format extension, because nginx picks the
    /// stored variant by Accept-header content negotiation. A ".jpg" here would
    /// pin every visitor to one format.
    /// </summary>
    [Fact]
    public async Task the_cover_url_names_no_image_format()
    {
        var product = await IngestFirstProductAsync();

        var page = StorefrontProjection.ToProductDetail(product, CoreProductId, Slug, MerchantName);

        page.ImageUrl.ShouldNotBeNull();
        page.ImageUrl.ShouldBe($"/covers/{CoreProductId:x8}/detail");
        Path.GetExtension(page.ImageUrl).ShouldBeEmpty();
    }

    /// <summary>ADR-0007: the merchant's own currency is authoritative and is never converted away.</summary>
    [Fact]
    public async Task the_offer_price_keeps_the_merchants_own_currency()
    {
        var product = await IngestFirstProductAsync();

        var offer = StorefrontProjection.ToProductDetail(product, CoreProductId, Slug, MerchantName).Offers.Single();

        offer.Price.Amount.ShouldBe(41.99m);
        offer.Price.Currency.ShouldBe("GBP");

        // No FX conversion has happened, so the indicative fields stay null
        // together rather than showing a stale figure as though it were current.
        offer.Price.ApproxAmount.ShouldBeNull();
        offer.Price.ApproxCurrency.ShouldBeNull();
        offer.Price.ApproxRateDate.ShouldBeNull();
    }

    /// <summary>
    /// ADR-0012: the redirect path is deterministic and contains no click id,
    /// so the response body is identical for every visitor and stays cacheable.
    /// It must also never be a direct merchant link, or the click goes
    /// unrecorded and the commission is lost.
    /// </summary>
    [Fact]
    public async Task the_buy_link_points_at_the_tracked_redirect_not_the_merchant()
    {
        var product = await IngestFirstProductAsync();

        var offer = StorefrontProjection.ToProductDetail(product, CoreProductId, Slug, MerchantName).Offers.Single();

        offer.OutPath.ShouldBe($"/out/{CoreProductId}/{FeedConfiguration.MerchantId}");
        offer.OutPath.ShouldNotContain("fixture-books.example.com");
    }

    [Fact]
    public async Task the_search_grid_entry_links_to_the_canonical_product_url()
    {
        var product = await IngestFirstProductAsync();

        var item = StorefrontProjection.ToSearchResultItem(product, CoreProductId, Slug);

        item.Id.ShouldBe(CoreProductId);
        item.Slug.ShouldBe(Slug);
        item.Title.ShouldBe("The Pragmatic Programmer");
        item.FromPrice.ShouldNotBeNull();
        item.FromPrice.Amount.ShouldBe(41.99m);

        // FIX-0001 carries no sale price, so no price-drop badge is claimed.
        item.PriceDropped.ShouldBeFalse();
    }

    /// <summary>
    /// The structured-data aggregate is what Google reads. A currency mismatch
    /// or an impossible low/high pair here is an invalid rich result.
    /// </summary>
    [Fact]
    public async Task the_structured_data_aggregate_is_internally_consistent()
    {
        var product = await IngestFirstProductAsync();

        var page = StorefrontProjection.ToProductDetail(product, CoreProductId, Slug, MerchantName);

        page.Aggregate.ShouldNotBeNull();
        page.Aggregate.OfferCount.ShouldBe(page.Offers.Count);
        page.Aggregate.LowPrice.ShouldBeLessThanOrEqualTo(page.Aggregate.HighPrice);
        page.Aggregate.PriceCurrency.ShouldBe(page.Offers.Single().Price.Currency);
    }
}
