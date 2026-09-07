# ADR-0012: The /out path is deterministic and carries no click id

- **Status:** Accepted
- **Date:** 2026-08-28

## Context

Outbound affiliate links go through `/out` so the click can be recorded and the
affiliate parameters applied. A natural design is to mint a click identifier when
the page renders and embed it in the link, giving a clean join between render and
click.

## Decision

The outbound path is **deterministic**:

```
/out/{productId}/{merchantId}
```

No click id, no nonce, no timestamp, no per-render token. The click id is
generated **at redirect time**, inside `OutController`.

## Consequences

### Positive

- **The product page stays cacheable.** A per-render click id would make every
  response unique, which defeats ISR across the highest-traffic page type on the
  site. That single consequence decides this.
- The URL is stable and shareable, and a copied link keeps working.
- Fewer moving parts: no token store, no expiry, no reconciliation of minted-but-
  never-clicked identifiers.

### Negative / accepted costs

- Render and click cannot be joined directly. Attribution relies on
  `productId`/`merchantId` plus the session identifier where consent allows.
- The path is guessable, so `/out` must validate that the product and merchant
  exist and that an active offer links them, rather than trusting the URL.

### Notes

`/out` is disallowed in `robots.txt`, and outbound links carry
`rel="sponsored nofollow"` — both required by search engine guidelines for paid
links, and both reinforcing that these URLs are not content.

The redirect itself is a 302 for the reasons set out in ADR-0010.
