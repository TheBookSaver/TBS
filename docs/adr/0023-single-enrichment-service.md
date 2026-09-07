# ADR-0023: Enrichment ships as one service with data access in a shared library

- **Status:** Proposed
- **Date:** 2026-09-03

## Context

Two enrichment pipelines were decided together: contributor authority
(ADR-0020) and Open Library work clustering (ADR-0021). They have opposite
runtime characteristics.

| | Contributor authority | Dump import |
|---|---|---|
| Cadence | Continuous | Quarterly |
| Duration | Ongoing, incremental | Hours |
| Bound by | Third-party rate limits | Disk and CPU |
| Resource profile | Negligible | Heavy |
| Failure mode | Retry the item | Restart the batch |

The codebase has precedent for splitting on exactly this line: `TBS.Services.Correlation`
and `TBS.Services.CorrelationSync` are separate services for a main worker and its catch-up
pass.

Two services is the textbook answer. The argument against it is that this is a
single bounded context serving one purpose, and the import is idle for most of
the quarter — two deployments, two Dockerfiles and two health surfaces for one
concern is overhead that buys isolation nobody has yet needed.

## Decision

**One service.** Both pipelines run as separate `BackgroundService` workers
within it.

**Data access lives in its own library**, not in the service project, following
the existing `TBS.DataAccess.*` convention. This is the load-bearing half of the
decision: it is what makes the packaging choice reversible. Splitting into two
services later becomes a project-reference change rather than a rewrite.

**The split criteria are fixed now**, so the trigger is observable rather than a
judgement call. Split into two services when any of these holds:

1. A dump import measurably starves the API worker — anchoring throughput drops
   during an import window.
2. The service's memory ceiling has to be sized for the import, making it
   wasteful for the 99% of the time it is only anchoring.
3. An import crash takes down anchoring often enough to matter.
4. The two pipelines need different deployment cadences.

## Consequences

### Positive

- One deployment, one Dockerfile, one health endpoint, one set of secrets.
- Shared data access and shared Open Library HTTP client, rate limiter and
  negative cache, with no cross-service coordination.
- The reversal path is cheap and the trigger for taking it is written down.

### Negative / accepted costs

- **A long bulk import shares a process with a latency-sensitive rate-limited
  worker.** This is the known risk. GC pressure and thread pool starvation
  during an import can slow anchoring, and criterion 1 exists to catch it.
- **One crash takes down both pipelines.** An unhandled exception in an import
  batch stops anchoring too.
- The service must be memory-sized for its heaviest workload, which it runs
  rarely — the waste criterion 2 watches for.
- Contributor authority (ADR-0020) does not depend on the Open Library datastore
  at all, so bundling them couples a pipeline that could ship independently to
  one that needs hardware (ADR-0022).

### Notes

The last cost is the sharpest one. Contributor authority is the smaller, higher
value pipeline and could ship before any dump infrastructure exists. Bundling
should not be allowed to delay it: if the import worker is not ready, the
service ships with one worker enabled and the other disabled by configuration.
