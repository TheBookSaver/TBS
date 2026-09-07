# ADR-0007: Merchant native currency is authoritative

- **Status:** Accepted
- **Date:** 2026-08-28

## Context

With UK merchants pricing in GBP and Irish merchants in EUR, a visitor sees mixed
currencies on one product page. A currency switcher was requested so prices could
be shown in the visitor's preferred currency.

## Decision

**The merchant's own currency is always the authoritative displayed price.** Any
converted figure is secondary, visually subordinate, prefixed with `≈`, and
clearly marked approximate.

Supporting decisions:

- Rates come from **ECB daily reference rates** via the Frankfurter API — free,
  no key, and authoritative enough to cite in a dispute.
- Rates are cached in `web.fx_rates` and refreshed on a timer. A provider outage
  never reaches a visitor.
- **Stale rates suppress conversion entirely.** Past `Fx:MaxRateAgeDays`, nothing
  is shown rather than an out-of-date number presented as current.
- **Conversion happens in the browser**, from a separate cacheable
  `/api/fx/rates` response.
- `AggregateOffer` structured data **excludes** foreign-currency offers rather
  than converting them.

`PriceDto` models the approximation as nullable scalar fields
(`ApproxAmount`, `ApproxCurrency`, `ApproxRateDate`) rather than a nested
`PriceDto`.

## Consequences

### Positive

- The displayed authoritative price is always one the visitor can actually pay.
  A converted figure is not payable — the merchant charges their own currency,
  the card issuer applies its own rate, and shipping or customs may apply.
- Price comparison sites are held to a high standard on price accuracy under UK
  and EU consumer law. This structure is defensible.
- Search and product responses stay identical for every visitor, so they remain
  cacheable. Server-side conversion would multiply the cache by the number of
  supported currencies.
- Structured data never asserts a price that cannot be paid, which protects
  rich-result eligibility.

### Negative / accepted costs

- Conversion is unavailable until hydration and the rates request completes.
- Sorting by price across mixed currencies uses a converted sort key stored in
  Elasticsearch, which is approximate. Accepted: a briefly imprecise sort order
  is harmless where a wrong displayed price is not.

### Notes

The scalar-field modelling is deliberate. Had the approximation been a nested
`PriceDto`, some future caller would eventually pass it where the real price
belongs and display an unpayable figure as authoritative. Different shapes make
the mistake hard to write.
