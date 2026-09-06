namespace TBS.Workers;

/// <summary>
/// A keyset cursor: a timestamp plus a tie-breaking identifier.
///
/// The identifier is what makes paging safe. A cursor of timestamp alone cannot
/// distinguish "I have seen all rows at 12:00:00.000" from "I have seen some of
/// them", so when a batch boundary falls in the middle of a group of rows
/// sharing a timestamp, the remainder is either skipped forever (if the next
/// query uses a strict &gt;) or replayed forever (if it uses &gt;=).
///
/// The legacy PriceCollector had exactly this bug. See docs/audit-findings.md
/// section 2.2.
/// </summary>
/// <param name="Timestamp">Position in the ordering column.</param>
/// <param name="AfterId">
/// Last identifier consumed at <paramref name="Timestamp"/>. Zero means the
/// start of that timestamp, so no row at it has been consumed yet.
/// </param>
public readonly record struct Watermark(DateTime Timestamp, long AfterId = 0)
{
    /// <summary>The beginning of time, before any row.</summary>
    public static Watermark Start => new(DateTime.MinValue);

    /// <summary>
    /// Returns the cursor positioned immediately after the given row.
    ///
    /// Three cases, deliberately spelled out rather than collapsed into a
    /// conditional, because getting any of them wrong loses or replays data:
    /// <list type="bullet">
    ///   <item>Newer timestamp: move to it and adopt the row's identifier. The
    ///   identifier is <em>not</em> reset to zero, because the row has been
    ///   consumed and re-reading it next cycle would be a replay.</item>
    ///   <item>Same timestamp: keep the position, take the larger identifier.
    ///   Max rather than assignment so an out-of-order batch cannot rewind the
    ///   cursor within a timestamp.</item>
    ///   <item>Older timestamp: ignore. A watermark must never move backwards.
    ///   The legacy PriceCollector allowed exactly that by advancing a
    ///   mapped_at cursor using an ingested_at value, and consequently never
    ///   converged. See docs/audit-findings.md section 2.1.</item>
    /// </list>
    /// </summary>
    public Watermark Advance(DateTime timestamp, long id)
    {
        if (timestamp > Timestamp)
        {
            return new Watermark(timestamp, id);
        }

        if (timestamp == Timestamp)
        {
            return new Watermark(Timestamp, Math.Max(AfterId, id));
        }

        return this;
    }

    /// <summary>
    /// True when <paramref name="other"/> is strictly ahead of this cursor.
    /// Used to assert forward-only movement before persisting.
    /// </summary>
    public bool IsBehind(Watermark other) =>
        other.Timestamp > Timestamp ||
        (other.Timestamp == Timestamp && other.AfterId > AfterId);

    public override string ToString() => $"{Timestamp:O}#{AfterId}";
}
