# ADR-0010: Affiliate click recording — consent scope and dual write

- **Status:** Accepted
- **Date:** 2026-08-28

## Context

Affiliate clicks are the revenue event. Every outbound click must be recorded, or
commission cannot be reconciled against merchant reports.

This collides with cookie consent: if click recording required analytics consent,
every rejection would mean unreconcilable revenue.

Separately, the redirect is on the revenue path — it must be fast and must not
fail if a downstream store is unavailable.

## Decision

**Scope split by legal basis:**

- The **server-side click record** is always written. PECR governs storage on the
  user's device; a server-side log of a request the user deliberately made is not
  device storage. It is processed under legitimate interest as a record of a
  commercial transaction.
- The **session identifier** — which correlates clicks across a visit — *is*
  device storage, and is written only with analytics consent. Without consent the
  click is recorded with a null session id.

**Dual write:**

| Store | Role |
|---|---|
| PostgreSQL `web.affiliate_clicks` | Financial truth; reconciliation, disputes |
| ClickHouse `affiliate_clicks` | Analytics; conversion rates, merchant performance |

**Delivery:** clicks are queued to a bounded `Channel` and drained by a
`BackgroundService`. The redirect is issued immediately.

The redirect is **302**, never 301.

## Consequences

### Positive

- Revenue is reconcilable for 100% of clicks regardless of consent choice, while
  the consent decision is still honoured for anything stored on the device.
- Each store is queried by the engine suited to it — transactional lookups in
  Postgres, aggregation in ClickHouse.
- The visitor is redirected without waiting for either write.
- A bounded channel applies backpressure and surfaces overload, rather than
  spawning unbounded work.

### Negative / accepted costs

- Two stores can disagree. Postgres is authoritative by definition; ClickHouse is
  reconstructable from it.
- A crash can lose queued clicks. Accepted for now; the queue is bounded and
  drained continuously.
- IP addresses are stored hashed with a secret salt, so they cannot be used for
  anything beyond fraud detection.

### Notes

The original implementation used fire-and-forget `Task.Run`, which loses work
silently under load and during shutdown, on the one code path where losing work
means losing money. It was replaced.

302 rather than 301 matters: a 301 is cached by the browser permanently, so a
later click would go straight to the merchant without ever reaching `/out` — and
the click would never be recorded. The commission would be earned and never
attributed.
