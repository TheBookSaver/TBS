using System.Runtime.CompilerServices;
using TBS.DataModel;
using TBS.DataModel.Models.Merchant;
using TBS.DataModel.Models.Product;
using TBS.FeedEngine.Abstractions;
using TBS.FeedEngine.Sources;

namespace TBS.FeedEngine.Paging;

/// <summary>
/// Fetches a single page of a feed. Matches
/// <see cref="Sources.HttpFeedSource.FetchPageAsync"/>, but as a delegate so
/// the paging logic can be exercised without an HTTP stack.
/// </summary>
public delegate Task<Result<Stream>> FeedPageFetcher(
    MerchantFeed feed, int? pageNumber, CancellationToken ct);

/// <summary>
/// Drives page-by-page reading of a merchant feed.
///
/// The three providers (Amazon, GenericCsv, GoogleShopping) each carried an
/// identical copy of this loop, and each had the same defect: the loop was
/// written as <c>for (var i = 0; i &lt; feed.MaxPages; i++)</c>, so when the
/// page budget ran out the method simply fell off the end of the loop and
/// returned. The caller could not distinguish "the feed ended" from "we stopped
/// counting", and every remaining page was dropped without a trace.
///
/// See docs/audit-findings.md section 2.4.
/// </summary>
public static class PagedFeedReader
{
    /// <summary>
    /// Safety ceiling applied when a feed does not configure one.
    ///
    /// Truly unbounded paging is not an option: a misconfigured or misbehaving
    /// endpoint that always returns data would spin forever, and an ingestion
    /// worker that never finishes a merchant starves every merchant behind it.
    /// The ceiling exists to bound that failure, not to bound normal operation,
    /// which is why reaching it is reported as an error rather than treated as
    /// a successful end of feed.
    /// </summary>
    public const int DefaultMaxPages = 10_000;

    /// <summary>
    /// Reads every page of <paramref name="feed"/>, yielding each parsed item.
    ///
    /// Terminates normally when the feed says it is finished, which is any of:
    /// the feed is not paginated at all; a page came back with no items; or a
    /// page repeated the previous page's first item, which is how some APIs
    /// signal the end instead of returning an empty page.
    ///
    /// If instead the page ceiling is reached, a failure result is yielded
    /// before terminating. That case is genuinely ambiguous, since the only way
    /// to distinguish "exactly N pages" from "more than N pages" is to fetch
    /// N+1, so it is surfaced rather than guessed at.
    /// </summary>
    /// <param name="feed">Feed configuration, including paging parameters.</param>
    /// <param name="fetchPage">Fetches a single page.</param>
    /// <param name="parsePage">Parses one fetched page into items.</param>
    /// <param name="merchantId">Merchant, used only for diagnostics.</param>
    public static async IAsyncEnumerable<Result<MerchantProduct>> ReadAllPagesAsync(
        MerchantFeed feed,
        FeedPageFetcher fetchPage,
        Func<Stream, IAsyncEnumerable<Result<MerchantProduct>>> parsePage,
        int merchantId,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(feed);
        ArgumentNullException.ThrowIfNull(fetchPage);
        ArgumentNullException.ThrowIfNull(parsePage);

        // A null page number means the feed is not paginated: fetch once.
        var page = string.IsNullOrWhiteSpace(feed.PagingParamName)
            ? (int?)null
            : feed.PagingStartValue ?? 1;

        // A configured MaxPages is an operator's ceiling and is respected.
        // MerchantFeed defaults it to 500. Zero or negative is treated as unset
        // rather than as "fetch nothing", which is what the legacy loop did:
        // for (i = 0; i < 0; i++) never executes, so a feed whose ceiling was
        // explicitly zeroed silently ingested nothing at all and reported
        // success.
        var maxPages = feed.MaxPages > 0 ? feed.MaxPages : DefaultMaxPages;

        string? previousFirstExternalId = null;
        var pagesRead = 0;

        while (true)
        {
            var fetched = await fetchPage(feed, page, ct);
            if (!fetched.IsSuccess)
            {
                yield return Result<MerchantProduct>.Fail(fetched.Error!);
                yield break;
            }

            var itemCount = 0;
            string? firstExternalId = null;

            await foreach (var result in parsePage(fetched.Value!).WithCancellation(ct))
            {
                if (result.IsSuccess && firstExternalId is null)
                {
                    firstExternalId = result.Value!.ExternalId;
                }

                itemCount++;
                yield return result;
            }

            pagesRead++;

            // Normal terminations: the feed told us it is done.
            if (page is null || itemCount == 0)
            {
                yield break;
            }

            if (firstExternalId is not null && firstExternalId == previousFirstExternalId)
            {
                yield break;
            }

            // Abnormal termination: we stopped, the feed did not. Report it.
            if (pagesRead >= maxPages)
            {
                yield return Result<MerchantProduct>.Fail(
                    $"Merchant {merchantId} feed {feed.Id} stopped at the {maxPages}-page " +
                    $"ceiling with a full page still being returned. The remaining pages were " +
                    $"not ingested. Raise MaxPages for this feed, or investigate why it is " +
                    $"paging without end.");
                yield break;
            }

            previousFirstExternalId = firstExternalId;
            page++;

            if (feed.PageDelayMs > 0)
            {
                await Task.Delay(feed.PageDelayMs, ct);
            }
        }
    }
}
