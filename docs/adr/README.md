# Architecture Decision Records

Short, append-only records of significant decisions and the reasoning behind
them.

An ADR captures **why** a decision was made, not just what was decided. The
"what" is visible in the code; the "why" is the part that gets lost, and it is
the part that stops a future change from silently undoing something deliberate.

## Rules

- **Never edit a decision after it is accepted.** If it changes, write a new ADR
  and mark the old one `Superseded by ADR-NNNN`. The superseded reasoning still
  has value — it explains what was tried.
- **Numbers are permanent.** Never reused, never renumbered.
- **One decision per record.** If it needs "and also", it is two ADRs.
- Write it when the decision is made, while the alternatives are still fresh.

## Status values

| Status | Meaning |
|---|---|
| `Proposed` | Agreed in principle, not yet implemented |
| `Accepted` | Implemented and in effect |
| `Superseded` | Replaced — points to the ADR that replaced it |
| `Deprecated` | No longer applies, with nothing replacing it |

## Index

| # | Decision | Status |
|---|---|---|
| [0001](0001-monorepo-for-tbs-web.md) | Keep TBS.Web in the existing monorepo | Accepted |
| [0002](0002-nextjs-with-dotnet-bff.md) | Next.js frontend with a .NET backend-for-frontend | Accepted |
| [0003](0003-separate-user-database.md) | Separate PostgreSQL instance for user data | Accepted |
| [0004](0004-identity-cookies-no-oidc.md) | ASP.NET Core Identity with cookies, no OIDC server | Accepted |
| [0005](0005-server-side-filtering.md) | Search filtering and faceting are server-side only | Accepted |
| [0006](0006-single-canonical-url-region-personalisation.md) | One canonical URL per book; region is personalisation | Accepted |
| [0007](0007-native-currency-authoritative.md) | Merchant native currency is authoritative | Accepted |
| [0008](0008-faceted-navigation-indexation-policy.md) | Faceted navigation indexation policy | Accepted |
| [0009](0009-two-cookie-consent-split.md) | Consent state is split across two cookies | Accepted |
| [0010](0010-affiliate-click-recording.md) | Affiliate click recording: consent scope and dual write | Accepted |
| [0011](0011-ef-core-confined-to-identity.md) | EF Core is confined to Identity; Dapper elsewhere | Accepted |
| [0012](0012-deterministic-out-path.md) | The /out path is deterministic and carries no click id | Accepted |
| [0013](0013-id-authoritative-product-urls.md) | Product URLs are id-authoritative, slug is cosmetic | Accepted |
| [0014](0014-english-only-elasticsearch-analysis.md) | Elasticsearch analysis is English-only | Accepted |
| [0015](0015-central-package-management.md) | Central Package Management across the solution | Accepted |
| [0016](0016-deployment-topology.md) | Deployment topology: production split by domain, not by tier | Proposed |
| [0017](0017-hand-built-ui-with-headless-primitives.md) | UI components are hand-built; headless primitives only where focus management is hard | Proposed |
| [0018](0018-open-library-corroborating-not-authoritative.md) | Open Library is a corroborating source, never authoritative | Proposed |
| [0019](0019-open-library-enrichment-scope.md) | Open Library enrichment is limited to contributor authority and work clustering | Proposed |
| [0020](0020-contributor-authority-viaf-isni.md) | Contributor identity anchors to VIAF and ISNI, with Open Library as the bridge | Proposed |
| [0021](0021-open-library-dump-baseline-api-delta.md) | Open Library corpus is dump-seeded with API deltas and periodic re-baselining | Proposed |
| [0022](0022-open-library-datastore-on-backend-box.md) | The Open Library datastore lives on the backend box | Proposed |
| [0023](0023-single-enrichment-service.md) | Enrichment ships as one service with data access in a shared library | Proposed |
| [0024](0024-cpm-transitive-pinning.md) | Central Package Management pins transitive dependencies | Accepted |
| [0025](0025-foundation-tier.md) | Cross-cutting service concerns live in a Foundation tier | Accepted |
| [0026](0026-keyset-watermark-contract.md) | Incremental progress uses a keyset watermark with a tie-breaking id | Accepted |
| [0027](0027-kafka-at-least-once-reconciliation.md) | Correlation events are at-least-once, with a scan as the source of truth | Accepted |
| [0028](0028-self-hosted-cover-images.md) | Cover images are downloaded, transcoded and self-hosted | Proposed |
| [0029](0029-cover-image-storage-raid0.md) | Cover image storage is a single RAID 0 array | Proposed |
