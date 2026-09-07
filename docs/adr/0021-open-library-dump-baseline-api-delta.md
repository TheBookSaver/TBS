# ADR-0021: Open Library corpus is dump-seeded with API deltas and periodic re-baselining

- **Status:** Proposed
- **Date:** 2026-09-03

## Context

Work clustering (ADR-0019) requires a lookup per ISBN. The catalogue is expected
to reach tens of millions of editions as merchant feeds from large marketplaces
are onboarded, and it grows continuously.

Two acquisition strategies were considered.

**API only.** Query Open Library per ISBN through a rate-limited worker. Requires
no bulk storage and no import pipeline. At a polite request rate, tens of
millions of lookups is measured in years of wall-clock time. Not viable at the
projected catalogue size — though it would be entirely adequate for a catalogue
of thousands, and remains the right choice for the contributor pipeline
(ADR-0020), whose working set is far smaller.

**Dump only.** Open Library publishes full snapshots monthly. Each dump is
complete, not incremental. A dump-only strategy means new merchant titles wait
up to a month for enrichment, and new releases are exactly the segment where
Open Library coverage is weakest anyway.

Neither is sufficient alone. The relevant dump variants also differ sharply:
`ol_dump_*` holds the latest revision of each record; `ol_cdump_*` holds every
revision of every record, including full edit history. The latter is far larger
and is not wanted.

## Decision

**Dump for the baseline, API for the delta, periodic re-baseline.**

- Seed from `ol_dump_editions`, `ol_dump_works` and `ol_dump_authors`. Never
  `ol_cdump_*`.
- Filter on import. Retain only records carrying an ISBN, projected to the
  fields ADR-0019 puts in scope. The full dump is transient working data; the
  resident store is a fraction of it.
- Stream the decompressed dump through the importer using Npgsql
  `BeginBinaryImport`. Do not use server-side `COPY FROM 'path'`, which executes
  inside the PostgreSQL container's filesystem and would couple the importer and
  the database through a shared mount.
- ISBNs absent from the baseline are enqueued to a rate-limited API worker via a
  bounded `Channel`, following the existing `ClickTrackingQueue` pattern. Never
  called inline on an ingestion path.
- API misses are cached negatively **with a TTL**, not permanently. A record
  absent today may exist in two months.
- **Re-baseline quarterly, not monthly.** Load into a fresh schema, validate,
  then swap.

**Provenance survives the swap.** Every row carries its source (`dump` or
`api`). API-sourced rows are re-applied after the swap. This is built into the
importer from the first version, not retrofitted.

**Open Library keys are treated as references into a mutable namespace.** At
each re-baseline, held keys that no longer resolve or now redirect are followed
or cleared. Descriptive fields are not re-propagated (ADR-0018); only identity
links are reconciled.

## Consequences

### Positive

- New titles are enriched within the API worker's turnaround rather than waiting
  for the next dump.
- Quarterly rather than monthly re-baselining cuts import load by two thirds,
  and the baseline is a corroborating source whose staleness is tolerable by
  ADR-0018.
- Filtering on import means the resident database is sized by the catalogue, not
  by Open Library.

### Negative / accepted costs

- **The swap will erase API-sourced rows if provenance is not handled.** This is
  the specific failure this record exists to prevent: it presents as data
  vanishing on a quarterly cycle, with a three-month gap between cause and
  symptom.
- Quarterly re-baselining means more accumulated drift per run, so each
  reconciliation diff is larger and more likely to need human review than a
  monthly cadence would produce.
- Scratch space during import must hold the decompressed working set alongside
  the live database, so peak disk is well above steady state.
- The catalogue's actual ISBN count is **unmeasured**. It is the input that
  justifies this strategy over API-only, and it should be measured before the
  importer is provisioned against real hardware. If the catalogue turns out to
  be far smaller than projected, ADR-0021 should be superseded by an API-only
  strategy and the storage commitment dropped entirely.

### Notes

Before building diff and reconciliation machinery, diff two consecutive dumps
and count how many changed records actually intersect the catalogue. If the
answer is small, the correct implementation is a report in `TBS.Admin` and a
human, not a reconciliation engine.
