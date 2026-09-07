# ADR-0014: Elasticsearch analysis is English-only

- **Status:** Accepted
- **Date:** 2026-08-28

## Context

The `books` index originally carried a Turkish analysis chain — Turkish
lowercase, stemming and stopwords — added when an Idefix (Turkish retailer) feed
was used during development. Turkey is not a target market, and that feed was
test-only.

Multi-analyzer mappings are not free: every analyzed field carries a `.turkish`
sub-field, which costs index size, indexing time and mapping complexity, and each
query must decide which analyzer to search against.

## Decision

The index uses a single `english_book` analyzer. The Turkish chain and all
`.turkish` sub-fields are removed.

Alongside this, `TRY` defaults were replaced with `GBP` across configuration,
migrations and seed data, and the Idefix feed was retired in favour of a UK
fixture feed.

## Consequences

### Positive

- Smaller index, faster indexing, simpler queries — no per-query analyzer
  selection.
- Mapping matches the actual market. Turkish stemming applied to English titles
  produces noise, not recall.
- Currency defaults now reflect the launch markets, so a missing currency in a
  feed degrades to something plausible rather than to Turkish lira.

### Negative / accepted costs

- **Adding any second language is a mapping change plus a full reindex.**
  Elasticsearch cannot add an analyzed sub-field to existing documents in place.
  For a catalogue of this size that is a planned operation, not a deployment.
- Non-English titles in the current catalogue are analyzed with English rules.
  Acceptable while both markets are English-speaking.

### Notes

Removing this cost nothing today and would have cost a reindex later. Reinstating
it will cost a reindex whenever it happens — so the decision is genuinely about
*when* to pay, and paying at expansion time, with real requirements, is better
than carrying the weight speculatively.

Any future market with a distinct language should revisit this together with
ADR-0006, since a translated market also needs `hreflang` and separate URLs.
