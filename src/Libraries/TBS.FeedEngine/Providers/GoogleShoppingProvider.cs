using Microsoft.Extensions.DependencyInjection;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel;
using TBS.DataModel.Models.Merchant;
using TBS.DataModel.Models.Product;
using TBS.FeedEngine.Abstractions;
using TBS.FeedEngine.Paging;
using TBS.FeedEngine.Parsers;
using TBS.FeedEngine.Sources;

namespace TBS.FeedEngine.Providers;

/// <summary>
/// Google Shopping RSS2 XML feed provider. The actual field mapping (g:price, g:brand, etc.)
/// comes from the merchant's selected <see cref="FeedSchema"/> (e.g. "Google Shopping XML"),
/// not from this class, so the same schema can be reused across any number of merchants.
/// </summary>
public class GoogleShoppingProvider(
    IFeedSource source,
    [FromKeyedServices(FeedFormats.Xml)] IFeedParser parser,
    IMerchantFeedRepository feedRepository,
    IFeedSchemaRepository schemaRepository) : IMerchantProvider
{
    public string ProviderType => "GoogleShopping";

    public async IAsyncEnumerable<Result<MerchantProduct>> FetchAndParseAsync(
        Merchant merchant,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        var feeds = await feedRepository.GetByMerchantIdAsync(merchant.Id, ct);
        var feed = feeds.FirstOrDefault(f => f.IsActive);
        if (feed?.SchemaId is null)
        {
            yield return Result<MerchantProduct>.Fail($"Merchant {merchant.Id} has no active feed with a schema assigned.");
            yield break;
        }

        var schema = await schemaRepository.GetByIdAsync(feed.SchemaId.Value, ct);
        if (schema is null)
        {
            yield return Result<MerchantProduct>.Fail($"Feed schema {feed.SchemaId} not found.");
            yield break;
        }

        // Paging, page-repeat detection and the page ceiling all live in
        // PagedFeedReader. This method's only job is resolving the feed and its
        // schema, then handing over.
        await foreach (var result in PagedFeedReader.ReadAllPagesAsync(
            feed,
            source.FetchPageAsync,
            content => parser.ParseAsync(content, merchant.Id, schema, ct),
            merchant.Id,
            ct))
        {
            yield return result;
        }
    }
}
