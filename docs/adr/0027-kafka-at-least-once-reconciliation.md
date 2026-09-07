# ADR-0027: Correlation events are at-least-once, with a scan as the source of truth

- **Status:** Accepted
- **Date:** 2026-09-08

## Context

`TBS.Services.Correlation` publishes a `CorrelationDoneMessage` to Redpanda when
a listing is correlated to a product. `TBS.Services.CorrelationSync` consumes it
and upserts the mapping into ClickHouse A.

The legacy consumer had a defect that inverted its own log message
(`audit-findings.md` 2.3). On a handler exception it logged "offset not
committed" and moved to the next message. Kafka offsets are cumulative, so the
*next* successful commit committed the failed message's offset along with it.
The message was silently dropped while the log claimed it had been retained —
worse than either dropping or blocking, because it defeats the investigation
that would find it.

Fixing the commit alone still leaves the real question: what should happen when a
message genuinely cannot be handled. The options are to block the partition, to
route to a dead-letter topic, or to skip and reconcile from elsewhere.

## Decision

**Delivery is at-least-once.** `EnableAutoCommit = false`; the offset is
committed only after the handler succeeds. The upsert into ClickHouse A is
idempotent, so redelivery is harmless.

**On shutdown, do not commit.** An `OperationCanceledException` with
cancellation requested returns without committing, so the message is redelivered
on restart.

**On failure, retry with exponential backoff** up to `MaxHandlerAttempts`.

**When retries are exhausted, log at Error, commit, and move on.** The log states
plainly that the message is being skipped and that the catch-up scan will
reconcile it.

**The catch-up scan is the authoritative path.** It reads correlated listings
from PostgreSQL on a watermark (ADR-0026) and upserts their mappings regardless
of what the event path did. The event stream is a latency optimisation over it,
not the system of record.

Blocking on a poison message was rejected: it stalls the partition and stops
every later correlation, to protect one record the scan re-derives within an
interval. A dead-letter topic was rejected for the same reason — a queue nobody
reads, holding data already durable in PostgreSQL.

## Consequences

### Positive

- No silent loss. Every outcome is either committed after success, redelivered,
  or logged at Error naming the key.
- A poison message costs one record's freshness rather than a stalled partition.
- Redpanda can be down entirely and correctness is unaffected; only latency
  degrades, because the scan still runs.
- No dead-letter infrastructure to build, monitor, or drain.

### Negative / accepted costs

- **Correctness depends on the catch-up scan actually running.** If it is
  disabled, misconfigured, or its watermark is wrong, skipped messages are lost
  with only an Error log as evidence. This is the load-bearing assumption and
  the thing to alert on.
- A skipped message stays unreconciled until the next scan interval, so the two
  datastores are briefly inconsistent by design.
- At-least-once means the handler must stay idempotent. A future non-idempotent
  side effect — an email, a counter increment — would be wrong here and the
  design gives no warning at the point of the mistake.
- Repeated Error-level skips indicate a systemic problem but do not stop the
  service, so they need monitoring rather than relying on failure to be noticed.

### Notes

The general shape is worth stating: this is a fast path with a slow
authoritative path behind it, and it is only sound while the slow path is truly
authoritative. The moment the event stream carries something the scan cannot
re-derive from PostgreSQL, this decision no longer holds and the skip becomes
real data loss.
