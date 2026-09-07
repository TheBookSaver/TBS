# ADR-0018: Open Library is a corroborating source, never authoritative

- **Status:** Proposed
- **Date:** 2026-09-03

## Context

The catalogue is built from merchant feeds. `CoreProductCandidate` carries
`contributing_merchant_count` precisely because agreement between independent
merchants is the existing confidence signal. Open Library is being introduced as
an additional metadata source, which raises the question of what happens when it
disagrees with a merchant.

The tempting framing is "Open Library is the bibliographic source of truth."
That framing is wrong and worth rejecting explicitly, because it is the default
assumption anyone will bring to the integration.

Open Library is a crowd-sourced wiki. It contains ISBNs attached to the wrong
edition, works that should be merged, works that have been merged and should be
split, and records altered by anonymous editors with no review process. Its
coverage is weakest exactly where the commercial catalogue is most active:
recent releases.

The genuine ISBN authorities are the national registration agencies and their
commercial aggregators (Bowker, Nielsen). They are paid services and are not in
scope. Open Library is a free best-effort approximation of them, and must be
treated as one.

## Decision

Merchant-supplied data remains authoritative for everything a visitor sees.
Open Library is a **corroborating** source.

Concretely:

- Where Open Library and merchant data **agree**, confidence in the value rises.
  Nothing is written.
- Where they **disagree**, the disagreement is recorded for review. Open Library
  never overwrites a populated merchant value.
- Where merchant data is **absent**, Open Library may fill the null.
- Open Library data is never promoted into the catalogue without a provenance
  marker distinguishing it from merchant-sourced data.

**Enrichment never blocks ingestion.** A product is created, indexed and made
sellable from merchant data alone. Anchoring is an eventually-consistent pass
that improves the record afterwards. No ingestion path waits on an Open Library
lookup, and no product is withheld because a lookup missed.

## Consequences

### Positive

- A wiki edit, whether a genuine error or vandalism, cannot silently change a
  live product page.
- A monthly dump cannot introduce unreviewed churn into visitor-facing copy.
- Open Library availability is irrelevant to whether the site can ingest and
  sell. An outage degrades enrichment freshness only.
- Conflicts become a reviewable signal rather than a silent overwrite, which
  makes bad Open Library data discoverable instead of invisible.

### Negative / accepted costs

- Merchant data stays authoritative even where Open Library is demonstrably more
  accurate. This is deliberate: the cost of being wrong in the merchant's favour
  is lower than the cost of an unreviewed wiki edit reaching production.
- Conflicts accumulate and need somewhere to go. `TBS.Admin` is the natural
  home, and that queue is unbounded if nobody works it.
- Every enriched field needs a provenance marker, which is schema weight on
  tables that would otherwise be simpler.
- "Corroboration" is only meaningful if disagreements are actually examined.
  If the review queue is ignored, this degrades to "we ignore Open Library",
  which is a worse outcome than either extreme chosen deliberately.

### Notes

The wording matters. An earlier draft of this integration described Open Library
as a "source of truth for ISBNs and editions". That phrasing, left in place,
would eventually justify letting it overwrite merchant data — which is the
specific failure this record exists to prevent.
