using System.Text;
using TBS.DataModel;
using TBS.DataModel.Models.Merchant;
using TBS.DataModel.Models.Product;
using TBS.FeedEngine.Paging;

namespace TBS.FeedEngine.Tests.Paging;

/// <summary>
/// The legacy providers each wrote this loop as
/// <c>for (var i = 0; i &lt; feed.MaxPages; i++)</c>, so exhausting the page
/// budget fell out of the loop and returned normally. The caller could not tell
/// "the feed ended" from "we stopped counting", and every remaining page was
/// dropped silently. See docs/audit-findings.md section 2.4.
///
/// These tests pin the four ways paging can end and, critically, that only one
/// of them is silent.
/// </summary>
public class PagedFeedReaderTests
{
    private static MerchantFeed PagedFeed(int maxPages = 500, int pageDelayMs = 0) => new()
    {
        Id = 7,
        PagingParamName = "page",
        PagingStartValue = 1,
        MaxPages = maxPages,
        PageDelayMs = pageDelayMs,
    };

    private static MerchantFeed UnpagedFeed() => new()
    {
        Id = 7,
        PagingParamName = null,
        MaxPages = 500,
        PageDelayMs = 0,
    };

    private static Stream PageMarker(int page) =>
        new MemoryStream(Encoding.UTF8.GetBytes($"page-{page}"));

    /// <summary>
    /// Builds a fetcher over a fixed number of pages, each yielding
    /// <paramref name="itemsPerPage"/> items with unique external ids. Pages
    /// beyond the end come back empty, which is how a real feed signals the end.
    /// </summary>
    private static FeedPageFetcher FetcherOver(int totalPages, List<int>? requested = null) =>
        (feed, page, ct) =>
        {
            requested?.Add(page ?? -1);
            return Task.FromResult(Result<Stream>.Ok(PageMarker(page ?? 1)));
        };

    private static Func<Stream, IAsyncEnumerable<Result<MerchantProduct>>> ParserYielding(
        int totalPages, int itemsPerPage)
    {
        return stream =>
        {
            using var reader = new StreamReader(stream);
            var marker = reader.ReadToEnd();
            var page = int.Parse(marker.Replace("page-", string.Empty));

            return Emit(page);

            async IAsyncEnumerable<Result<MerchantProduct>> Emit(int p)
            {
                await Task.Yield();
                if (p > totalPages)
                {
                    yield break; // empty page: end of feed
                }

                for (var i = 0; i < itemsPerPage; i++)
                {
                    yield return Result<MerchantProduct>.Ok(new MerchantProduct
                    {
                        MerchantId = 1,
                        ExternalId = $"p{p}-i{i}",
                        Title = $"Item {p}.{i}",
                        Currency = "GBP",
                    });
                }
            }
        };
    }

    private static async Task<List<Result<MerchantProduct>>> DrainAsync(
        MerchantFeed feed,
        FeedPageFetcher fetcher,
        Func<Stream, IAsyncEnumerable<Result<MerchantProduct>>> parser,
        CancellationToken ct = default)
    {
        var results = new List<Result<MerchantProduct>>();
        await foreach (var r in PagedFeedReader.ReadAllPagesAsync(feed, fetcher, parser, merchantId: 1, ct))
        {
            results.Add(r);
        }

        return results;
    }

    [Fact]
    public async Task reads_every_page_until_an_empty_one()
    {
        var requested = new List<int>();

        var results = await DrainAsync(PagedFeed(), FetcherOver(3, requested), ParserYielding(3, 2));

        results.Count.ShouldBe(6);
        results.ShouldAllBe(r => r.IsSuccess);
        // Pages 1..3 have data, page 4 comes back empty and ends the read.
        requested.ShouldBe([1, 2, 3, 4]);
    }

    [Fact]
    public async Task fetches_a_single_page_when_the_feed_is_not_paginated()
    {
        var requested = new List<int>();

        var results = await DrainAsync(UnpagedFeed(), FetcherOver(5, requested), ParserYielding(5, 3));

        results.Count.ShouldBe(3);
        requested.Count.ShouldBe(1);
    }

    /// <summary>
    /// Some APIs signal the end by repeating the last page rather than
    /// returning an empty one.
    /// </summary>
    [Fact]
    public async Task stops_when_a_page_repeats_the_previous_first_item()
    {
        var requested = new List<int>();

        FeedPageFetcher fetcher = (feed, page, ct) =>
        {
            requested.Add(page ?? -1);
            return Task.FromResult(Result<Stream>.Ok(PageMarker(page ?? 1)));
        };

        // Every page yields the same first external id.
        Func<Stream, IAsyncEnumerable<Result<MerchantProduct>>> parser = _ => Repeat();

        static async IAsyncEnumerable<Result<MerchantProduct>> Repeat()
        {
            await Task.Yield();
            yield return Result<MerchantProduct>.Ok(new MerchantProduct
            {
                MerchantId = 1,
                ExternalId = "always-the-same",
                Title = "x",
                Currency = "GBP",
            });
        }

        var results = await DrainAsync(PagedFeed(), fetcher, parser);

        // Two pages fetched: the second is recognised as a repeat.
        requested.Count.ShouldBe(2);
        results.ShouldAllBe(r => r.IsSuccess);
    }

    /// <summary>
    /// The regression test for the defect. A feed that keeps returning full
    /// pages must not be silently abandoned at the ceiling: the caller has to
    /// learn that the remaining pages were never ingested.
    /// </summary>
    [Fact]
    public async Task reports_a_failure_when_the_page_ceiling_is_reached()
    {
        // 100 pages of data, ceiling of 3.
        var results = await DrainAsync(PagedFeed(maxPages: 3), FetcherOver(100), ParserYielding(100, 2));

        var failures = results.Where(r => !r.IsSuccess).ToList();

        failures.Count.ShouldBe(1);
        failures[0].Error.ShouldNotBeNull();
        failures[0].Error!.ShouldContain("ceiling");
        failures[0].Error!.ShouldContain("not ingested");

        // The three pages that were read are still yielded: partial data plus a
        // loud failure beats silently dropping everything after page 3.
        results.Count(r => r.IsSuccess).ShouldBe(6);
    }

    [Fact]
    public async Task does_not_report_a_ceiling_failure_when_the_feed_ends_naturally()
    {
        // Exactly 3 pages of data and a ceiling of 3: page 4 returns empty, so
        // the feed ended on its own terms and nothing was truncated.
        var results = await DrainAsync(PagedFeed(maxPages: 4), FetcherOver(3), ParserYielding(3, 2));

        results.ShouldAllBe(r => r.IsSuccess);
        results.Count.ShouldBe(6);
    }

    /// <summary>
    /// A ceiling explicitly set to zero meant "never execute the loop" in the
    /// legacy code, so such a feed ingested nothing and still reported success.
    /// It is now treated as unset.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task treats_a_non_positive_ceiling_as_unset_rather_than_as_zero_pages(int maxPages)
    {
        var results = await DrainAsync(PagedFeed(maxPages: maxPages), FetcherOver(2), ParserYielding(2, 2));

        results.Count(r => r.IsSuccess).ShouldBe(4);
    }

    [Fact]
    public async Task surfaces_a_fetch_failure_and_stops()
    {
        var attempts = 0;

        FeedPageFetcher failing = (feed, page, ct) =>
        {
            attempts++;
            return Task.FromResult(page == 2
                ? Result<Stream>.Fail("upstream returned 503")
                : Result<Stream>.Ok(PageMarker(page ?? 1)));
        };

        var results = await DrainAsync(PagedFeed(), failing, ParserYielding(100, 2));

        attempts.ShouldBe(2);
        results.Last().IsSuccess.ShouldBeFalse();
        results.Last().Error.ShouldBe("upstream returned 503");
    }

    [Fact]
    public async Task propagates_parse_failures_without_stopping_the_read()
    {
        Func<Stream, IAsyncEnumerable<Result<MerchantProduct>>> parser = stream =>
        {
            using var reader = new StreamReader(stream);
            var page = int.Parse(reader.ReadToEnd().Replace("page-", string.Empty));
            return Emit(page);

            static async IAsyncEnumerable<Result<MerchantProduct>> Emit(int p)
            {
                await Task.Yield();
                if (p > 2) yield break;

                yield return Result<MerchantProduct>.Ok(new MerchantProduct
                {
                    MerchantId = 1,
                    ExternalId = $"p{p}-ok",
                    Title = "ok",
                    Currency = "GBP",
                });
                yield return Result<MerchantProduct>.Fail($"row {p} malformed");
            }
        };

        var results = await DrainAsync(PagedFeed(), FetcherOver(2), parser);

        // Both pages read despite the per-row failures.
        results.Count(r => r.IsSuccess).ShouldBe(2);
        results.Count(r => !r.IsSuccess).ShouldBe(2);
    }

    [Fact]
    public async Task honours_cancellation()
    {
        using var cts = new CancellationTokenSource();

        FeedPageFetcher fetcher = (feed, page, ct) =>
        {
            if (page >= 2) cts.Cancel();
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(Result<Stream>.Ok(PageMarker(page ?? 1)));
        };

        var act = async () => await DrainAsync(PagedFeed(), fetcher, ParserYielding(100, 2), cts.Token);

        await Should.ThrowAsync<OperationCanceledException>(act);
    }

    [Fact]
    public async Task rejects_null_arguments()
    {
        await Should.ThrowAsync<ArgumentNullException>(async () =>
            await DrainAsync(PagedFeed(), null!, ParserYielding(1, 1)));

        await Should.ThrowAsync<ArgumentNullException>(async () =>
            await DrainAsync(PagedFeed(), FetcherOver(1), null!));
    }
}
