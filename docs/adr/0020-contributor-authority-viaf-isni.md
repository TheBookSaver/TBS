# ADR-0020: Contributor identity anchors to VIAF and ISNI, with Open Library as the bridge

- **Status:** Proposed
- **Date:** 2026-09-03

## Context

`Contributor` records identity at name level, not person level. Its own summary
states the constraint: *"two people sharing a normalised name are one row,
because feed data carries nothing that could separate them"*, and
`M0026_CreateContributors` enforces uniqueness on `NormalisedName`. The
consequence is recorded in the model as a publishing restriction: *"Do not
publish an indexable page backed by a contributor until authority anchoring
exists."*

Author pages are a significant organic search surface for a book site, so this
restriction has a real cost. Merchant feeds will never lift it — they carry a
name string and nothing that could disambiguate two people who share it.

The model already anticipates the resolution: `Contributor` declares
`OpenLibraryKey`, `ViafId` and `Isni` side by side, all null.

The question is which of the three is the anchor and which are derived.

Open Library is the most convenient to query and the easiest to match against by
name, but it is a wiki (ADR-0018) and its author records are duplicated and
merged unpredictably. VIAF is an aggregation of national library authority
files. ISNI is a registration agency with assigned, stable identifiers. Both are
curated by institutions with editorial process. Wikidata often holds the
cleanest cross-links between all three.

## Decision

**VIAF and ISNI are the authority. Open Library is a bridge, not the anchor.**

- `ViafId` and `Isni` are the identity anchors. Once set, they are the basis for
  asserting that a contributor row is a specific person.
- `OpenLibraryKey` is retained as a lookup convenience and a route to VIAF/ISNI
  via Open Library's outbound authority links. It is not sufficient on its own
  to lift the publishing restriction.
- `IsActive` remains the manual publishing gate and is never set by the
  anchoring pass. Anchoring makes a contributor *eligible* for review; a human
  publishes it.

An anchor is written automatically only where the target field is null. A
*changed* anchor on an already-anchored contributor is never applied
automatically — it is queued for review in `TBS.Admin`, because an author
cluster split or merge silently reattributing books is a worse outcome than a
stale anchor.

## Consequences

### Positive

- The publishing restriction in `Contributor` becomes liftable per-contributor,
  on institutional identifiers rather than on wiki data.
- Anchoring to a stable registration identifier means the anchor survives Open
  Library key churn (see ADR-0021), rather than being invalidated by it.
- The working set is bounded by the contributors merchants actually carry, not
  by Open Library's author corpus. This is the smaller of the two pipelines by a
  wide margin and can proceed via API alone.

### Negative / accepted costs

- Two hops (name to Open Library, Open Library to VIAF/ISNI) means two chances
  to be wrong, and the first hop is the unreliable one. Name-to-authority
  matching is the hard part of this pipeline and will not be fully automatable.
- Coverage is partial. Institutional authority files favour authors held by
  national libraries — established and academic authors are well covered,
  self-published and very recent authors frequently are not.
- Contributors that cannot be anchored stay unpublishable indefinitely. This is
  the correct outcome but means author pages will never cover the full
  contributor table.
- A review queue with no reviewer is a queue that grows. Same exposure as
  ADR-0018.

### Notes

`ContributorKind` is not an identity signal and must not be used as one. The
same person can be author on one title and translator on another; anchoring is
per person, not per role.
