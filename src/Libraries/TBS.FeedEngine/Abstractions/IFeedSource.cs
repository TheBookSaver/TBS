using TBS.DataModel;
using TBS.DataModel.Models.Merchant;

namespace TBS.FeedEngine.Abstractions;

public interface IFeedSource
{
    /// <summary>HTTP | FTP | API | LOCAL</summary>
    string SourceType { get; }
    Task<Result<Stream>> FetchAsync(int merchantId, CancellationToken ct = default);

    /// <summary>
    /// Fetches a single page of <paramref name="feed"/>. When
    /// <paramref name="pageNumber"/> is null, or the feed has no
    /// <see cref="MerchantFeed.PagingParamName"/> configured, the feed is
    /// fetched unpaged.
    /// </summary>
    /// <remarks>
    /// Implementations must not decide when paging stops: a source cannot see
    /// the feed's format or contents, so it cannot tell an empty result page
    /// from a differently-worded "no more pages" page. That judgement belongs
    /// to <see cref="Paging.PagedFeedReader"/>, which parses each page.
    ///
    /// Declared here rather than only on HttpFeedSource so that providers can
    /// depend on the abstraction. The signature matches
    /// <see cref="Paging.FeedPageFetcher"/> so it can be passed as that delegate.
    /// </remarks>
    Task<Result<Stream>> FetchPageAsync(MerchantFeed feed, int? pageNumber, CancellationToken ct = default);
}
