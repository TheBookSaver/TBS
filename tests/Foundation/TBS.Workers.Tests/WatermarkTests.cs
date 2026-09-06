namespace TBS.Workers.Tests;

/// <summary>
/// The cursor arithmetic that the two legacy PriceCollector defects came down
/// to. See docs/audit-findings.md sections 2.1 and 2.2.
/// </summary>
public class WatermarkTests
{
    private static DateTime At(int second, int ms = 0) =>
        new(2026, 1, 1, 12, 0, second, ms, DateTimeKind.Utc);

    [Fact]
    public void Start_is_before_any_row() =>
        Watermark.Start.ShouldBe(new Watermark(DateTime.MinValue, 0));

    [Fact]
    public void Advance_to_a_newer_timestamp_adopts_that_rows_id()
    {
        var cursor = new Watermark(At(0), 500);

        var advanced = cursor.Advance(At(1), 7);

        advanced.ShouldBe(new Watermark(At(1), 7));
    }

    /// <summary>
    /// The identifier must not reset to zero when the timestamp advances. The
    /// row has been consumed, so a cursor of (newTimestamp, 0) would re-select
    /// it on the next cycle. The legacy ElasticSync did reset to zero and got
    /// away with it only because its write was an idempotent upsert.
    /// </summary>
    [Fact]
    public void Advance_to_a_newer_timestamp_does_not_reset_the_id_to_zero()
    {
        var advanced = new Watermark(At(0), 500).Advance(At(1), 7);

        advanced.AfterId.ShouldNotBe(0);
        advanced.AfterId.ShouldBe(7);
    }

    [Fact]
    public void Advance_within_the_same_timestamp_moves_only_the_id()
    {
        var cursor = new Watermark(At(5), 10);

        var advanced = cursor.Advance(At(5), 11);

        advanced.ShouldBe(new Watermark(At(5), 11));
    }

    /// <summary>
    /// Max rather than assignment, so a batch that arrives out of order within
    /// a timestamp cannot rewind the cursor and cause a replay.
    /// </summary>
    [Fact]
    public void Advance_within_the_same_timestamp_never_lowers_the_id()
    {
        var cursor = new Watermark(At(5), 99);

        cursor.Advance(At(5), 3).ShouldBe(new Watermark(At(5), 99));
    }

    /// <summary>
    /// The defect behind audit finding 2.1: the legacy PriceCollector advanced
    /// its correlation watermark with an ingested_at value while the query
    /// ordered by mapped_at. For a product ingested long ago but correlated
    /// today, that drove the cursor backwards and the scan never converged.
    /// </summary>
    [Fact]
    public void Advance_ignores_an_older_timestamp()
    {
        var cursor = new Watermark(At(10), 4);

        cursor.Advance(At(1), 999).ShouldBe(cursor);
    }

    [Fact]
    public void Advance_ignores_an_older_timestamp_even_with_a_higher_id()
    {
        var cursor = new Watermark(At(10), 4);

        cursor.Advance(At(9), long.MaxValue).ShouldBe(cursor);
    }

    [Fact]
    public void Advance_distinguishes_sub_second_timestamps()
    {
        var cursor = new Watermark(At(0, 100), 1);

        cursor.Advance(At(0, 101), 2).ShouldBe(new Watermark(At(0, 101), 2));
        cursor.Advance(At(0, 99), 2).ShouldBe(cursor);
    }

    public class IsBehind
    {
        [Fact]
        public void is_true_for_a_newer_timestamp() =>
            new Watermark(At(0), 5).IsBehind(new Watermark(At(1), 0)).ShouldBeTrue();

        [Fact]
        public void is_true_for_a_higher_id_at_the_same_timestamp() =>
            new Watermark(At(0), 5).IsBehind(new Watermark(At(0), 6)).ShouldBeTrue();

        [Fact]
        public void is_false_for_an_identical_cursor() =>
            new Watermark(At(0), 5).IsBehind(new Watermark(At(0), 5)).ShouldBeFalse();

        [Fact]
        public void is_false_for_a_lower_id_at_the_same_timestamp() =>
            new Watermark(At(0), 5).IsBehind(new Watermark(At(0), 4)).ShouldBeFalse();

        [Fact]
        public void is_false_for_an_older_timestamp() =>
            new Watermark(At(5), 0).IsBehind(new Watermark(At(1), long.MaxValue)).ShouldBeFalse();
    }
}
