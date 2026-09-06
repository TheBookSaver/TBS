namespace TBS.Workers.Tests;

/// <summary>
/// End-to-end paging behaviour against an in-memory table.
///
/// The important test here is
/// <see cref="processes_every_row_when_many_share_the_boundary_timestamp"/>,
/// which reproduces the exact shape of legacy audit finding 2.2: a page
/// boundary falling inside a group of rows that share a timestamp. The legacy
/// PriceCollector lost those rows permanently. It fails against a bare
/// timestamp predicate and passes against a keyset one.
/// </summary>
public class WatermarkProcessorTests
{
    private sealed record Row(DateTime Ts, long Id, string Payload = "");

    private static readonly DateTime Base = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Offset from a fixed base rather than constructing a DateTime from a
    /// second component, so tests using more than 59 distinct timestamps stay
    /// representable.
    /// </summary>
    private static DateTime At(int second, int ms = 0) =>
        Base.AddSeconds(second).AddMilliseconds(ms);

    /// <summary>In-memory watermark store.</summary>
    private sealed class FakeStore : IWatermarkStore
    {
        private readonly Dictionary<string, Watermark> values = [];

        public int WriteCount { get; private set; }

        public Task<Watermark> GetAsync(string key, CancellationToken ct = default) =>
            Task.FromResult(values.TryGetValue(key, out var w) ? w : Watermark.Start);

        public Task SetAsync(string key, Watermark watermark, CancellationToken ct = default)
        {
            values[key] = watermark;
            WriteCount++;
            return Task.CompletedTask;
        }

        public Watermark Current(string key) => values.TryGetValue(key, out var w) ? w : Watermark.Start;
    }

    /// <summary>
    /// A correct keyset fetcher: strictly after (ts, id), ordered by both.
    /// This is the predicate every ported repository query must use.
    /// </summary>
    private static WatermarkPageFetcher<Row> KeysetFetcher(IReadOnlyList<Row> table, Action? onFetch = null) =>
        (cursor, batchSize, _) =>
        {
            onFetch?.Invoke();

            var page = table
                .Where(r => r.Ts > cursor.Timestamp ||
                           (r.Ts == cursor.Timestamp && r.Id > cursor.AfterId))
                .OrderBy(r => r.Ts).ThenBy(r => r.Id)
                .Take(batchSize)
                .ToList();

            var next = WatermarkProcessor.CursorAfter(cursor, page, r => r.Ts, r => r.Id);
            return Task.FromResult(new WatermarkPage<Row>(page, next));
        };

    private static (WatermarkProcessor Processor, FakeStore Store) Build()
    {
        var store = new FakeStore();
        return (new WatermarkProcessor(store), store);
    }

    [Fact]
    public async Task processes_all_rows_across_multiple_pages()
    {
        var table = Enumerable.Range(1, 25).Select(i => new Row(At(i), i)).ToList();
        var (processor, _) = Build();
        var seen = new List<Row>();

        var total = await processor.ProcessAsync<Row>(
            "k", batchSize: 10, KeysetFetcher(table),
            (rows, _) => { seen.AddRange(rows); return Task.CompletedTask; });

        total.ShouldBe(25);
        seen.Count.ShouldBe(25);
        seen.Select(r => r.Id).ShouldBe(Enumerable.Range(1, 25).Select(i => (long)i));
    }

    /// <summary>
    /// The regression test for audit finding 2.2.
    ///
    /// Twelve rows share a single timestamp and the page size is five, so two
    /// page boundaries fall inside the group. A cursor without a tie-breaker
    /// would either skip the remainder (strict &gt;) or loop forever (&gt;=).
    /// </summary>
    [Fact]
    public async Task processes_every_row_when_many_share_the_boundary_timestamp()
    {
        var table = Enumerable.Range(1, 12).Select(i => new Row(At(0), i)).ToList();
        var (processor, _) = Build();
        var seen = new List<Row>();

        var total = await processor.ProcessAsync<Row>(
            "k", batchSize: 5, KeysetFetcher(table),
            (rows, _) => { seen.AddRange(rows); return Task.CompletedTask; });

        total.ShouldBe(12);
        seen.Select(r => r.Id).ShouldBe(Enumerable.Range(1, 12).Select(i => (long)i));
    }

    /// <summary>
    /// Every row shares one timestamp and the group is an exact multiple of the
    /// page size, so the final page is full and the loop must still terminate.
    /// </summary>
    [Fact]
    public async Task terminates_when_the_last_page_is_exactly_full()
    {
        var table = Enumerable.Range(1, 10).Select(i => new Row(At(0), i)).ToList();
        var (processor, _) = Build();
        var fetches = 0;

        var total = await processor.ProcessAsync<Row>(
            "k", batchSize: 5, KeysetFetcher(table, () => fetches++),
            (_, _) => Task.CompletedTask);

        total.ShouldBe(10);
        // Two full pages plus one empty page proving the tail was reached.
        fetches.ShouldBe(3);
    }

    [Fact]
    public async Task does_not_reprocess_rows_on_a_second_run()
    {
        var table = Enumerable.Range(1, 7).Select(i => new Row(At(i), i)).ToList();
        var (processor, _) = Build();
        var seen = new List<Row>();

        Task Collect(IReadOnlyList<Row> rows, CancellationToken _)
        {
            seen.AddRange(rows);
            return Task.CompletedTask;
        }

        await processor.ProcessAsync<Row>("k", 3, KeysetFetcher(table), Collect);
        var second = await processor.ProcessAsync<Row>("k", 3, KeysetFetcher(table), Collect);

        second.ShouldBe(0);
        seen.Count.ShouldBe(7);
    }

    [Fact]
    public async Task picks_up_only_rows_appended_since_the_last_run()
    {
        var table = new List<Row> { new(At(1), 1), new(At(2), 2) };
        var (processor, _) = Build();

        await processor.ProcessAsync<Row>("k", 10, KeysetFetcher(table), (_, _) => Task.CompletedTask);

        table.Add(new Row(At(3), 3));
        var seen = new List<Row>();

        var total = await processor.ProcessAsync<Row>(
            "k", 10, KeysetFetcher(table),
            (rows, _) => { seen.AddRange(rows); return Task.CompletedTask; });

        total.ShouldBe(1);
        seen.Single().Id.ShouldBe(3);
    }

    /// <summary>
    /// A row inserted with the same timestamp as one already consumed, but a
    /// higher id, must still be picked up. Without the tie-breaker the cursor
    /// would have moved past that whole timestamp.
    /// </summary>
    [Fact]
    public async Task picks_up_a_late_row_at_an_already_consumed_timestamp()
    {
        var table = new List<Row> { new(At(1), 1), new(At(1), 2) };
        var (processor, _) = Build();

        await processor.ProcessAsync<Row>("k", 10, KeysetFetcher(table), (_, _) => Task.CompletedTask);

        table.Add(new Row(At(1), 3));
        var seen = new List<Row>();

        var total = await processor.ProcessAsync<Row>(
            "k", 10, KeysetFetcher(table),
            (rows, _) => { seen.AddRange(rows); return Task.CompletedTask; });

        total.ShouldBe(1);
        seen.Single().Id.ShouldBe(3);
    }

    [Fact]
    public async Task persists_the_cursor_after_every_page_not_only_at_the_end()
    {
        var table = Enumerable.Range(1, 9).Select(i => new Row(At(i), i)).ToList();
        var (processor, store) = Build();

        await processor.ProcessAsync<Row>("k", 3, KeysetFetcher(table), (_, _) => Task.CompletedTask);

        // Three full pages, so three writes. Per-page persistence is what makes
        // a crash resume from the last completed page instead of replaying all.
        store.WriteCount.ShouldBe(3);
        store.Current("k").ShouldBe(new Watermark(At(9), 9));
    }

    /// <summary>
    /// A crash after processing but before the cursor is persisted replays that
    /// page. That is the at-least-once guarantee, and it is why processPage
    /// must be idempotent. Asserted so the contract is not quietly assumed.
    /// </summary>
    [Fact]
    public async Task resumes_from_the_last_persisted_cursor_after_a_failure()
    {
        var table = Enumerable.Range(1, 9).Select(i => new Row(At(i), i)).ToList();
        var (processor, store) = Build();
        var seen = new List<long>();
        var pages = 0;

        var act = async () => await processor.ProcessAsync<Row>(
            "k", 3, KeysetFetcher(table),
            (rows, _) =>
            {
                if (++pages == 3)
                {
                    throw new InvalidOperationException("destination unavailable");
                }

                seen.AddRange(rows.Select(r => r.Id));
                return Task.CompletedTask;
            });

        await Should.ThrowAsync<InvalidOperationException>(act);

        // Two pages committed before the failure.
        store.Current("k").ShouldBe(new Watermark(At(6), 6));
        seen.ShouldBe([1, 2, 3, 4, 5, 6]);

        // Resuming continues from row 7, with no gap and no replay.
        var resumed = new List<long>();
        var total = await processor.ProcessAsync<Row>(
            "k", 3, KeysetFetcher(table),
            (rows, _) => { resumed.AddRange(rows.Select(r => r.Id)); return Task.CompletedTask; });

        total.ShouldBe(3);
        resumed.ShouldBe([7, 8, 9]);
    }

    [Fact]
    public async Task does_not_write_the_cursor_when_there_is_nothing_to_do()
    {
        var (processor, store) = Build();

        var total = await processor.ProcessAsync<Row>(
            "k", 10, KeysetFetcher([]), (_, _) => Task.CompletedTask);

        total.ShouldBe(0);
        store.WriteCount.ShouldBe(0);
    }

    /// <summary>
    /// A fetcher returning a cursor that has not advanced would spin forever.
    /// Failing loudly is better than a worker that appears busy and makes no
    /// progress, which is the hardest kind of fault to notice.
    /// </summary>
    [Fact]
    public async Task throws_when_the_fetcher_returns_a_cursor_that_did_not_advance()
    {
        var (processor, _) = Build();

        WatermarkPageFetcher<Row> stuck = (cursor, _, _) =>
            Task.FromResult(new WatermarkPage<Row>([new Row(At(1), 1)], cursor));

        var act = async () => await processor.ProcessAsync<Row>(
            "k", 10, stuck, (_, _) => Task.CompletedTask);

        (await Should.ThrowAsync<InvalidOperationException>(act))
            .Message.ShouldContain("did not advance");
    }

    [Fact]
    public async Task stops_at_maxPages_rather_than_looping_indefinitely()
    {
        var table = Enumerable.Range(1, 100).Select(i => new Row(At(i), i)).ToList();
        var (processor, _) = Build();

        var total = await processor.ProcessAsync<Row>(
            "k", batchSize: 10, KeysetFetcher(table),
            (_, _) => Task.CompletedTask,
            maxPages: 3);

        total.ShouldBe(30);
    }

    [Fact]
    public async Task honours_cancellation_between_pages()
    {
        var table = Enumerable.Range(1, 100).Select(i => new Row(At(i), i)).ToList();
        var (processor, _) = Build();
        using var cts = new CancellationTokenSource();

        var act = async () => await processor.ProcessAsync<Row>(
            "k", 10, KeysetFetcher(table),
            (_, _) => { cts.Cancel(); return Task.CompletedTask; },
            cts.Token);

        await Should.ThrowAsync<OperationCanceledException>(act);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task rejects_a_blank_watermark_key(string key)
    {
        var (processor, _) = Build();

        await Should.ThrowAsync<ArgumentException>(async () =>
            await processor.ProcessAsync<Row>(key, 10, KeysetFetcher([]), (_, _) => Task.CompletedTask));
    }

    [Fact]
    public async Task rejects_a_non_positive_batch_size()
    {
        var (processor, _) = Build();

        await Should.ThrowAsync<ArgumentOutOfRangeException>(async () =>
            await processor.ProcessAsync<Row>("k", 0, KeysetFetcher([]), (_, _) => Task.CompletedTask));
    }

    public class CursorAfter
    {
        [Fact]
        public void folds_advance_over_the_page()
        {
            var rows = new List<Row> { new(At(1), 1), new(At(1), 2), new(At(3), 9) };

            var cursor = WatermarkProcessor.CursorAfter(Watermark.Start, rows, r => r.Ts, r => r.Id);

            cursor.ShouldBe(new Watermark(At(3), 9));
        }

        [Fact]
        public void returns_the_start_cursor_for_an_empty_page()
        {
            var start = new Watermark(At(5), 3);

            WatermarkProcessor.CursorAfter(start, Array.Empty<Row>(), r => r.Ts, r => r.Id)
                              .ShouldBe(start);
        }

        /// <summary>
        /// Out-of-order rows cannot drag the cursor backwards, so a fetcher that
        /// forgets its ORDER BY degrades to replay rather than data loss.
        /// </summary>
        [Fact]
        public void never_moves_backwards_even_if_the_page_is_unordered()
        {
            var rows = new List<Row> { new(At(9), 9), new(At(1), 1) };

            var cursor = WatermarkProcessor.CursorAfter(Watermark.Start, rows, r => r.Ts, r => r.Id);

            cursor.ShouldBe(new Watermark(At(9), 9));
        }
    }
}
