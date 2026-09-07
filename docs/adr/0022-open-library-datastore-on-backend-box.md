# ADR-0022: The Open Library datastore lives on the backend box

- **Status:** Proposed
- **Date:** 2026-09-03

## Context

ADR-0016 splits production across two Hetzner boxes by **domain, not tier**: the
backend box owns catalogue PostgreSQL, ClickHouse A, Redpanda and the ingestion
services; the frontend box owns ClickHouse B, Elasticsearch, user PostgreSQL and
the visitor-facing tier. It explicitly rejects Proxmox and tier-based splitting.

The Open Library corpus (ADR-0021) needs a PostgreSQL instance. Three placements
were considered.

**A separate VM.** The initial instinct, and inconsistent with ADR-0016, which
deliberately moved away from VMs.

**A third dedicated box.** Cleanest isolation for a heavy, bursty import. But
ADR-0016 allocates the third box to staging, and buying a fourth to serve a
quarterly batch job is poor value for a workload that is idle almost all the
time.

**The backend box.** Enrichment is unambiguously ingestion-domain work by
ADR-0016's own logic — it consumes merchant-derived identifiers and writes
catalogue-adjacent data, and no visitor request path touches it.

The objection to the backend box is real: it already carries roughly 26 GB of
memory limits across ClickHouse A, PostgreSQL and Redpanda, and a bulk import is
IO-hostile in exactly the way that disturbs `TBS.Services.Correlation` and
`TBS.Services.LakeProcessor`.

## Decision

The Open Library datastore runs on the **backend box**, as a separate PostgreSQL
instance alongside catalogue `thebooksaver` — not as a schema within it.

Following ADR-0003's precedent, separation is by instance, and the
no-cross-database-joins rule applies. Nothing in the correlation path,
`TBS.Services.CoreApi` or `TBS.Web` queries it at request time. The only outward flow is the
promotion of a narrow authority projection into `thebooksaver`, in the same shape as
`TBS.Services.LakeProcessor` promoting ClickHouse A data into PostgreSQL.

It runs in a container with a **host bind mount**, never an anonymous volume,
per ADR-0016's rule for stateful services.

Import IO contention is managed operationally rather than architecturally:
re-baselining is quarterly (ADR-0021) and scheduled against a known-quiet
ingestion window.

## Consequences

### Positive

- No fourth box, and no return to VMs.
- Consistent with ADR-0016's domain split rather than an exception to it.
- The enrichment pipeline and the ingestion services it serves are co-located,
  so no bulk enrichment data crosses the vSwitch.
- A backend box outage already degrades freshness rather than availability
  (ADR-0016); losing enrichment alongside it changes nothing about that
  characteristic.

### Negative / accepted costs

- **IO contention during re-baselining is real and only mitigated by
  scheduling.** If a quarterly import is found to disturb correlation
  throughput, the mitigation is a third box and this record should be
  superseded.
- The backend box's memory allocation grows by another PostgreSQL instance,
  against an allocation ADR-0016 already flags as substantial.
- Peak disk during import (ADR-0021) must be provisioned on a box that is
  already the storage-heavy one.
- Bind mounts tie the instance to a host path, so relocating it later is a
  deliberate data migration — the same cost ADR-0016 records for ClickHouse B.

### Notes

This placement assumes the projected catalogue size in ADR-0021. If that
measurement comes back much smaller and the strategy moves to API-only, this
record becomes moot rather than wrong — there would be no datastore to place.
