# ADR-0011: EF Core is confined to Identity; Dapper everywhere else

- **Status:** Accepted
- **Date:** 2026-08-28

## Context

The codebase uses Dapper with FluentMigrator throughout. ASP.NET Core Identity,
however, ships an EF Core store, and reimplementing `IUserStore` and its
companion interfaces by hand is a large amount of security-sensitive code that
nobody should write twice.

EF Core also brought a concrete conflict: `Microsoft.EntityFrameworkCore` 10.0.3
depends on Npgsql 10.0.3, while the rest of the solution pins Npgsql 9.0.3 —
producing NU1605 downgrade errors under `TreatWarningsAsErrors`.

## Decision

EF Core is used **only** for ASP.NET Core Identity, inside `TBS.Web.Identity`.
Every other data access path — catalogue, wishlists, consent, clicks — uses
Dapper.

Npgsql is pinned to 9.0.3 solution-wide, with EF Core's transitive requirement
overridden.

Schema ownership follows the same split (see ADR-0003): EF Core migrations own
`identity.*`, FluentMigrator owns `web.*`.

## Consequences

### Positive

- The Identity store is Microsoft's, not ours. Password hashing, lockout, token
  handling and security stamps stay maintained upstream.
- One Npgsql version across the solution, so provider behaviour is consistent
  everywhere.
- Query behaviour outside Identity remains explicit SQL with no ORM translation
  layer to reason about.

### Negative / accepted costs

- **Two migration systems** against one database, with an ordering dependency:
  `web.*` tables carry foreign keys to `identity.users`, so EF migrations must
  run first. `TBS.Web.Migrations` polls for `identity.users` before proceeding
  rather than assuming ordering.
- Pinning Npgsql below EF Core's declared requirement is a compatibility risk
  that must be re-verified on every EF Core upgrade.
- `EnableLegacyTimestampBehavior` is set for compatibility with existing
  `timestamp without time zone` columns. This is a legacy switch and a known
  future migration cost.

### Notes

The alternative — upgrading Npgsql to 10.x solution-wide — would have forced a
coordinated upgrade of every service in the repository, driven purely by a
website feature. Confining EF Core keeps that blast radius closed.
