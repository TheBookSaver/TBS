# ADR-0003: Separate PostgreSQL instance for user data

- **Status:** Accepted
- **Date:** 2026-08-28

## Context

The website introduces user accounts, wishlists, cookie consent records and
affiliate click reconciliation. All of this is personal data. The operational
catalogue database (`thebooksaver`) already exists and is written continuously by the
ingestion services.

The options were a new schema inside the existing database, or a separate
instance.

## Decision

A separate PostgreSQL instance, `thebooksaver_users`, with its own credentials,
backup policy and retention rules.

Within it, ownership is split by schema:

| Schema | Owner | Contents |
|---|---|---|
| `identity.*` | EF Core migrations | users, roles, claims, tokens |
| `web.*` | FluentMigrator (`TBS.Web.Migrations`) | merchant links, wishlists, consent, clicks |

Baskets, wishlists and price alerts live **in this same instance** — not a third
database. They are user-owned and transactional, and must stay consistent with
the user row.

## Consequences

### Positive

- **PII isolation.** GDPR obligations — encryption at rest, retention, right to
  erasure — apply to one database rather than to the entire product catalogue.
- **Blast radius.** A bug in `TBS.Services.LakeProcessor` cannot reach user passwords,
  because it holds no credentials for this instance.
- **Different workloads.** The catalogue is write-heavy batch ingestion; this is
  small, transactional and latency-sensitive. They can be tuned independently.

### Negative / accepted costs

- **No cross-database joins.** `wishlist_items.product_id` and
  `merchant_users.merchant_id` are bare integers with no foreign key. Every read
  must tolerate a dangling reference.
- A second instance to back up, patch and monitor.
- Two migration tools operating on one database, with an ordering dependency
  (see ADR-0011).

### Notes

The dangling-reference consequence is real and shaped the design elsewhere:
`wishlist_items` carries denormalised title/author/image snapshots precisely
because a saved book whose product has disappeared must still render. Without
that, a saved list would silently lose entries, which users read as data loss.
