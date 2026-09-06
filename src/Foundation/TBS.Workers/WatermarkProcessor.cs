namespace TBS.Workers;

/// <summary>Persistence for watermark cursors.</summary>
public interface IWatermarkStore
{
    Task<Watermark> GetAsync(string key, CancellationToken cancellationToken = default);

    Task SetAsync(string key, Watermark watermark, CancellationToken cancellationToken = default);
}

/// <summary>
/// One page of rows ordered by (timestamp, id), together with the cursor
/// position after the last row.
/// </summary>
/// <typeparam name="T">Row type.</typeparam>
/// <param name="Items">Rows in ascending (timestamp, id) order.</param>
/// <param name="Cursor">
/// Cursor after the final row, or the incoming cursor when empty.
/// </param>
public readonly record struct WatermarkPage<T>(IReadOnlyList<T> Items, Watermark Cursor)
{
    public static WatermarkPage<T> Empty(Watermark cursor) => new([], cursor);

    public int Count => Items.Count;
}

/// <summary>
/// Fetches one page of rows strictly after <paramref name="cursor"/>, ordered
/// ascending by (timestamp, id), limited to <paramref name="batchSize"/>.
///
/// The query must use a keyset predicate, not a bare timestamp comparison:
/// <code>
/// WHERE  (ts &gt; @Timestamp) OR (ts = @Timestamp AND id &gt; @AfterId)
/// ORDER  BY ts ASC, id ASC
/// LIMIT  @BatchSize
/// </code>
/// A bare <c>ts &gt; @Timestamp</c> loses every row that shares the boundary
/// timestamp with the last row of the previous page.
/// </summary>
public delegate Task<WatermarkPage<T>> WatermarkPageFetcher<T>(
    Watermark cursor,
    int batchSize,
    CancellationToken cancellationToken);

/// <summary>
/// Processes a keyset-paginated stream, persisting the cursor after each page.
///
/// This exists because the legacy solution implemented the same idea three
/// times at three different levels of correctness:
/// <list type="bullet">
///   <item><c>BHElasticSync</c> paged correctly with a timestamp and an id
///   tie-breaker. This class generalises that implementation.</item>
///   <item><c>BHCorrelationSync</c> had no tie-breaker and compensated by
///   rewinding the cursor five seconds on every pass, deliberately replaying a
///   window and relying on the write being idempotent.</item>
///   <item><c>BHPriceCollector</c> had neither. It lost rows at page
///   boundaries, and advanced a mapped_at cursor using an ingested_at value so
///   the cursor could move backwards and never converge.</item>
/// </list>
/// Both PriceCollector defects are fixed by construction here: the cursor
/// carries a tie-breaker, and <see cref="Watermark.Advance"/> refuses to move
/// backwards. See docs/audit-findings.md sections 2.1 and 2.2.
/// </summary>
public sealed class WatermarkProcessor(IWatermarkStore store)
{
    private readonly IWatermarkStore store =
        store ?? throw new ArgumentNullException(nameof(store));

    /// <summary>
    /// Drains pages until one comes back short, invoking
    /// <paramref name="processPage"/> for each and persisting the cursor after
    /// each page succeeds.
    ///
    /// Persisting per page rather than per run is deliberate: a crash mid-run
    /// resumes from the last completed page instead of replaying the whole
    /// tail. It also means <paramref name="processPage"/> must be idempotent
    /// for the page it was given, because a crash between processing and
    /// persisting will replay that page. At-least-once is the guarantee here;
    /// exactly-once is not available without a shared transaction across the
    /// destination and the watermark store.
    /// </summary>
    /// <returns>Total rows processed.</returns>
    public async Task<int> ProcessAsync<T>(
        string watermarkKey,
        int batchSize,
        WatermarkPageFetcher<T> fetchPage,
        Func<IReadOnlyList<T>, CancellationToken, Task> processPage,
        CancellationToken cancellationToken = default,
        int maxPages = 1_000)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(watermarkKey);
        ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);
        ArgumentNullException.ThrowIfNull(fetchPage);
        ArgumentNullException.ThrowIfNull(processPage);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxPages, 1);

        var cursor = await store.GetAsync(watermarkKey, cancellationToken).ConfigureAwait(false);
        var total = 0;

        for (var page = 0; page < maxPages; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var fetched = await fetchPage(cursor, batchSize, cancellationToken).ConfigureAwait(false);

            if (fetched.Count == 0)
            {
                break;
            }

            await processPage(fetched.Items, cancellationToken).ConfigureAwait(false);
            total += fetched.Count;

            // Forward-only. A fetcher that returns a cursor at or behind the
            // one it was given would cause an infinite loop, so treat it as a
            // programming error rather than spinning.
            if (!cursor.IsBehind(fetched.Cursor))
            {
                throw new InvalidOperationException(
                    $"Watermark '{watermarkKey}' did not advance: cursor was {cursor}, " +
                    $"fetcher returned {fetched.Cursor}. The page fetcher must return the " +
                    $"cursor positioned after its last row.");
            }

            cursor = fetched.Cursor;
            await store.SetAsync(watermarkKey, cursor, cancellationToken).ConfigureAwait(false);

            // A short page means the tail has been reached.
            if (fetched.Count < batchSize)
            {
                break;
            }
        }

        return total;
    }

    /// <summary>
    /// Computes the cursor after a page by folding
    /// <see cref="Watermark.Advance"/> over its rows.
    ///
    /// Fetchers should use this rather than taking a max of the timestamp
    /// column. Taking a max of a <em>different</em> column from the one the
    /// query ordered by is precisely the legacy PriceCollector defect.
    /// </summary>
    public static Watermark CursorAfter<T>(
        Watermark start,
        IReadOnlyList<T> items,
        Func<T, DateTime> timestampSelector,
        Func<T, long> idSelector)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(timestampSelector);
        ArgumentNullException.ThrowIfNull(idSelector);

        var cursor = start;
        foreach (var item in items)
        {
            cursor = cursor.Advance(timestampSelector(item), idSelector(item));
        }

        return cursor;
    }
}
