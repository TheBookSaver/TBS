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
/// Generic CSV provider - fallback for merchants without a specific provider.
/// Column mapping comes from the merchant's selected <see cref="FeedSchema"/> (feed_schemas table),
/// so multiple merchants can share the same CSV schema.
/// </summary>
public class GenericCsvProvider(
    IFeedSource source,
    [FromKeyedServices(FeedFormats.Csv)] IFeedParser parser,
    IMerchantFeedRepository feedRepository,
    IFeedSchemaRepository schemaRepository) : IMerchantProvider
{
    public string ProviderType => "GenericCsv";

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
