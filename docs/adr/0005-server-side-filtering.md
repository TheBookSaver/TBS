# ADR-0005: Search filtering and faceting are server-side only

- **Status:** Accepted
- **Date:** 2026-08-28

## Context

A proposal was raised to fetch a result set once and then filter it in the
browser, on the reasoning that this would reduce backend load.

## Decision

**All** filtering, sorting and pagination happens in Elasticsearch. Every filter,
sort and page change is a URL change producing a server-rendered page. Facet
counts come from Elasticsearch `aggs`.

Client-side state is used only for optimistic UI — showing a filter as selected
while the server round-trip completes.

## Consequences

### Positive

- **Facet counts are correct.** "Fiction (412)" requires knowledge of the whole
  result set. One page of 24 results knows nothing about the other 4,976
  matches, so client-side counts are either absent or wrong.
- **Pagination works.** Client-side filtering of a fetched page cannot paginate
  the underlying result set.
- **Sorting is global**, not a re-ordering of whatever happened to be fetched.
- **Filtered views are indexable.** Each is a real URL that renders server-side —
  which is what makes category and author landing pages possible at all.
- **Less data transferred**, not more: 24 results instead of every match.

### Negative / accepted costs

- Every filter interaction is a network round trip, so perceived latency depends
  on Elasticsearch response time and server render time.
- Elasticsearch must be sized for query volume rather than acting purely as a
  bulk fetch.

### Notes

The original premise was inverted. Filtering on an inverted index is what
Elasticsearch is best in the world at — a filter-context term query is typically
sub-millisecond and served from the filter cache. Moving that work to the browser
shifts it from the system optimised for it to the one that is not, while
transferring more data to do so.

Filters are placed in `filter` context rather than `must` precisely so they are
cached and contribute nothing to scoring.
