using TBS.DataModel.Models.Merchant;

namespace TBS.EndToEnd.Tests.Fakes;

/// <summary>
/// Builds the merchant, feed and schema the walking skeleton runs against.
///
/// The schema mirrors the built-in "Google Shopping XML" mappings seeded by
/// M0006_UpdateFeedSchemaFieldMappings verbatim. That is the point: the test is
/// only evidence that production works if it parses the feed the way production
/// is configured to. Inventing a convenient schema here would prove nothing.
/// </summary>
internal static class FeedConfiguration
{
    public const int MerchantId = 42;

    /// <summary>
    /// Copied from M0021_FixGoogleShoppingSchema, which is the mapping actually
    /// in the database — it supersedes M0006.
    ///
    /// The difference matters: M0006 mapped title/description/link to the plain
    /// RSS element names, and M0021 moved them to the g: namespace after a real
    /// merchant feed parsed every title as an empty string. Asserting against
    /// the superseded mapping would make this suite agree with itself while
    /// disagreeing with production, which is the one failure a walking skeleton
    /// exists to prevent.
    /// </summary>
    public const string GoogleShoppingFieldMappingsJson = """
        {
            "item_path": "//channel/item",
            "fields": {
                "external_id": "g:id",
                "title": "g:title",
                "description": "g:description",
                "link": "g:link",
                "image_link": "g:image_link",
                "availability": "g:availability",
                "price": "g:price",
                "sale_price": "g:sale_price",
                "gtin": "g:gtin",
                "mpn": "g:mpn",
                "brand": "g:brand",
                "condition": "g:condition",
                "adult": "g:adult",
                "google_product_category": "g:google_product_category",
                "product_type": "g:product_type",
                "item_group_id": "g:item_group_id"
            }
        }
        """;

    public static Merchant Merchant() => new()
    {
        Id = MerchantId,
        Name = "Fixture Books",
        Countries = ["GB"],
        ScrapingActive = true,
        PublishingActive = true,
    };

    public static FeedSchema GoogleShoppingSchema() => new()
    {
        Id = 1,
        Name = "Google Shopping XML (RSS 2.0 + g: namespace)",
        Format = "XML",
        FieldMappingsJson = GoogleShoppingFieldMappingsJson,
    };

    /// <summary>
    /// A paged feed. Paging is switched on deliberately so the skeleton proves
    /// the reader advances and then stops on the empty page, rather than only
    /// ever issuing a single request.
    /// </summary>
    public static MerchantFeed PagedGoogleShoppingFeed() => new()
    {
        Id = 1,
        MerchantId = MerchantId,
        Name = "Fixture Books Google Shopping feed",
        BaseUrl = "https://fixture-books.example.com/feed.xml",
        OriginalUrl = "https://fixture-books.example.com/feed.xml?page=1",
        Format = "XML",
        ProviderType = "GoogleShopping",
        SchemaId = 1,
        IsActive = true,
        PagingParamName = "page",
        PagingStartValue = 1,
        PageDelayMs = 0,
        MaxPages = 10,
    };
}
