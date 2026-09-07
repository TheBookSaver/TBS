# ADR-0008: Faceted navigation indexation policy

- **Status:** Accepted
- **Date:** 2026-08-28

## Context

Faceted navigation is the most common way a price comparison site destroys its
own SEO. Filter combinations generate effectively unlimited URLs, and crawl
budget gets spent on `?publisher=x&format=y&sort=price&page=41` instead of the
pages that could actually rank.

With no advertising budget, organic search is the entire growth channel, so this
is among the highest-consequence decisions in the project.

## Decision

Only **category** and **author** filtered pages are indexable. Everything else is
`noindex, follow` with a canonical to the unfiltered page.

A results page is **not** indexable when any of the following hold:

| Condition | Reason |
|---|---|
| A `?q=` site-search query | Unbounded user-generated URLs of near-zero individual value |
| A publisher filter | Real filter, no external search demand |
| A price-range filter | Same |
| A non-default sort | Same results in a different order — duplicate content |
| Page > 5 | Thin, near-duplicated, displaces useful pages |
| Zero results | Nothing to rank for; at scale it reads as a low-quality site |
| More than one facet stacked | Combinations multiply out |

The decision is computed **server-side** in `SearchMapper` and returned on
`SearchResponse.Indexable` and `FacetGroup.Indexable`. The frontend reports it;
it never recomputes it.

Facet links carry `rel="nofollow"` unless the server marked them indexable. Every
sort link is nofollowed. `/out/`, `/api/` and `/search?q=` are disallowed in
`robots.txt`.

## Consequences

### Positive

- Crawl budget concentrates on product pages and the two facet types with genuine
  search demand ("science fiction books", "tolkien books").
- The policy exists in exactly one place, so backend and frontend cannot drift.
- `noindex` is paired with `follow`: the page should not rank, but links out of
  it to individual books still deserve discovery.

### Negative / accepted costs

- Deliberately conservative. Some pages that could have ranked are excluded.
  Accepted: wrongly indexing produces a diluted, budget-wasting index; wrongly
  excluding costs one page.
- Publisher and format pages cannot rank without revisiting this ADR.

### Notes

Pagination is numbered and each page is a real URL. Canonical tags preserve the
`page` parameter — canonicalising page 2 to page 1 would hide the rest of the
catalogue from crawlers entirely.

Infinite scroll was rejected for the same reason.
