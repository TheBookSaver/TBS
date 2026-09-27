using TBS.DataModel.Models.Merchant;

namespace TBS.EndToEnd.Tests.Fakes;

/// <summary>
/// Merchant, feed and schema for Dubray Books - an Irish bookshop trading in EUR.
///
/// Deliberately a second merchant alongside <see cref="FeedConfiguration"/>'s GB/GBP
/// "Fixture Books". ADR-0007 carries the merchant's own currency through untouched, and a
/// suite where every merchant prices in one currency cannot catch a regression that
/// normalises it.
///
/// The schema is reused rather than redefined: both merchants are parsed by the canonical
/// Google Shopping mapping seeded by M0021, which is the mapping production runs.
/// </summary>
internal static class DubrayConfiguration
{
    public const int MerchantId = 77;

    public const string Page1 = "dubray-fiction-page-1.xml";
    public const string Page2Empty = "dubray-fiction-page-2-empty.xml";

    /// <summary>Cover re-hosting is permitted, per ADR-0028's per-merchant flag.</summary>
    public static Merchant Merchant() => new()
    {
        Id = MerchantId,
        Name = "Dubray Books",
        WebsiteUrl = "https://www.dubraybooks.ie",
        Countries = ["IE"],
        ScrapingActive = true,
        PublishingActive = true,
        CoverRehostingPermitted = true,
    };

    /// <summary>A merchant whose agreement does NOT cover re-hosting, for the permission gate.</summary>
    public static Merchant MerchantWithoutRehostingPermission() => new()
    {
        Id = MerchantId + 1,
        Name = "Merchant Without Permission",
        Countries = ["IE"],
        ScrapingActive = true,
        PublishingActive = true,
        CoverRehostingPermitted = false,
    };

    public static FeedSchema GoogleShoppingSchema() => new()
    {
        Id = 1,
        Name = "Google Shopping XML (RSS 2.0 + g: namespace)",
        Format = "XML",
        FieldMappingsJson = FeedConfiguration.GoogleShoppingFieldMappingsJson,
    };

    public static MerchantFeed Feed() => new()
    {
        Id = 2,
        MerchantId = MerchantId,
        Name = "Dubray Books fiction feed",
        BaseUrl = "https://www.dubraybooks.ie/feed.xml",
        OriginalUrl = "https://www.dubraybooks.ie/feed.xml?page=1",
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
