# ADR-0026: Incremental progress uses a keyset watermark with a tie-breaking id

- **Status:** Accepted
- **Date:** 2026-09-08

## Context

Several workers consume a table incrementally: PriceCollector, ElasticSync,
CorrelationSync and LakeProcessor each need to answer "what has arrived since I
last ran". Each had its own cursor implementation, and they were correct to
different degrees.

A cursor holding only a timestamp cannot distinguish "I have seen every row at
12:00:00.000" from "I have seen some of them". When a batch boundary falls
inside a group of rows sharing a timestamp, the next query either uses `>` and
skips the remainder permanently, or uses `>=` and replays rows forever. Both
failure modes were present in the legacy code (`audit-findings.md` 2.2).

A worse variant existed in PriceCollector: a cursor over `mapped_at` was being
advanced using an `ingested_at` value (`audit-findings.md` 2.1). Because the two
columns are unrelated, the cursor could move backwards, and the worker never
converged.

These are not bugs that surface in testing. They surface as a slow divergence
between two datastores that nobody notices until a price is wrong.

## Decision

One cursor type, `Watermark`, in `TBS.Workers`: a timestamp plus a tie-breaking
`AfterId`, with queries using the keyset form
`(ts, id) > (@watermarkTs, @watermarkId)`.

`Advance` handles three cases explicitly rather than collapsing them:

1. **Newer timestamp** — move to it and adopt the row's id. The id is *not*
   reset to zero; the row has been consumed, and re-reading it would be a replay.
2. **Same timestamp** — keep position, take `Math.Max` of the ids, so an
   out-of-order batch cannot rewind the cursor within a timestamp.
3. **Older timestamp** — ignore. A watermark never moves backwards.

`IsBehind` exists so forward-only movement can be asserted before the cursor is
persisted, rather than trusted.

**A watermark advances only over rows actually processed.** The cursor is
persisted after the batch succeeds, never derived from the query bound.

**The timestamp column advanced must be the column ordered by.** This is what
defect 2.1 violated, and it is the rule most easily broken by a later edit.

## Consequences

### Positive

- The skip and replay failure modes are structurally absent rather than fixed
  per service.
- The rule is one testable unit: 48 tests cover it, including the ordering and
  tie cases that the per-service versions never exercised.
- A new incremental worker gets correct paging by using the type.

### Negative / accepted costs

- Every consumed table must have a monotonic timestamp **and** a unique
  tie-breaking id, and must be indexed on the pair. A table without both cannot
  use this and needs a different approach.
- The keyset predicate is harder to read than `WHERE ts > @ts`, and its index
  requirement is easy to omit when adding a new consumer, which turns into a
  sequential scan rather than an error.
- Rows arriving with a timestamp earlier than the cursor are skipped by design.
  Where a source can back-date, this is data loss, and such a source needs a
  reconciliation pass rather than a watermark alone.

### Notes

The last cost is the one to watch. A watermark assumes the ordering column is
non-decreasing at insert. Clock skew across writers, or a batch importer setting
timestamps from source data, both break that assumption silently. Where the
source cannot guarantee it, pair the watermark with a periodic catch-up scan —
which is the arrangement ADR-0027 relies on for correlation.
