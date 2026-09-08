# ADR-0006: One canonical URL per book; region is personalisation

- **Status:** Accepted
- **Date:** 2026-08-28

## Context

The Book Saver launches in Ireland and the UK — two markets sharing a language.
Merchants differ by market, ship to different countries, and price in different
currencies.

The conventional approaches are country subdirectories (`/gb/`, `/ie/`), country
subdomains, or separate ccTLDs, each paired with `hreflang` annotations. For two
English-speaking markets, all three create near-duplicate content across URL
sets.

## Decision

**One canonical URL per book, globally.** No country segment, no `hreflang`, no
locale subdomains.

Region is a **personalisation layer** applied on top of a single page:

- Detected from a CDN-supplied country header, or chosen explicitly
- Stored in a readable `tbs_region` cookie
- Applied **in the browser**, from data the API returns for everyone

Consequently `OfferDto` returns `ShipsToCountries` — the raw country list — and
**not** a server-computed `shipsToUser` flag.

## Consequences

### Positive

- All link equity accumulates on a single URL per book instead of being split
  across market variants.
- No duplicate-content problem between two English-language markets, and no
  `hreflang` matrix to maintain.
- **The product response is identical for every visitor**, so it stays
  ISR-cacheable. A server-computed eligibility flag would either fragment the
  cache per country or, far worse, serve one visitor's regional view to another
  through a shared cache.
- Crawlers receive the complete, unfiltered offer list, because no region is
  known during a crawl.

### Negative / accepted costs

- Shipping eligibility is not visible in the server-rendered HTML, so it is not
  indexed. Acceptable: it is personalisation, not content.
- Converted prices and eligibility appear only after hydration.
- Expanding into a genuinely different language (German) will require adding
  translated content at `/de/` with `hreflang` — a later, additive change.

### Notes

Googlebot crawls predominantly from addresses with no meaningful region, so the
**undetected-region render is the version that gets indexed**. That is why
`shipsToUser` is tri-state and `null` must render as an available offer.
Collapsing `null` to `false` would publish a page showing nothing purchasable.
