# ADR-0013: Product URLs are id-authoritative; the slug is cosmetic

- **Status:** Accepted
- **Date:** 2026-08-28

## Context

Product URLs take the form `/book/{slug}-{id}`. Slugs are derived from titles,
and titles change — publishers correct them, feeds supply different variants, and
subtitle handling differs between merchants.

If the slug were part of the identity, every title correction would break an
indexed URL.

## Decision

**The id is authoritative. The slug is decoration.**

The route resolves the trailing numeric id and ignores the slug for lookup. If
the supplied slug does not match the current canonical slug, the response is a
**308 Permanent Redirect** to the canonical URL — never a 404.

Extraction uses an **end-anchored** regex, so only the final numeric segment is
treated as the id.

## Consequences

### Positive

- Title changes never break an existing indexed URL. Old links redirect
  permanently and pass their link equity to the canonical form.
- One canonical URL per product, enforced by redirect rather than by hope.
- Human-readable, keyword-bearing URLs without the fragility of slug-based
  lookup.

### Negative / accepted costs

- Product ids are exposed and enumerable. Accepted: the catalogue is public data
  and the API exposes no non-public product.
- An extra redirect hop for stale links.

### Notes

The end-anchoring is not incidental. A greedy or unanchored pattern parses
`catch-22-1984` as id `22`, silently serving the wrong book — a bug that produces
no error and would be found only by a reader noticing the page is about the wrong
novel. The anchored pattern reads only the trailing `1984`.

308 rather than 302 is deliberate: the move is permanent, and search engines
should transfer ranking signals rather than keep the old URL indexed.
