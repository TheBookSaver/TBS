# Naming Conventions

Decided before the rebuild began. These rules apply to every project ported into this
solution. See `audit-findings.md` for the analysis of the legacy `BookHawk` solution that
these conventions replace.

---

## 1. The two name spaces: code vs. brand

This is the most important rule, because getting it wrong is customer-visible.

| Context | Form | Examples |
|---|---|---|
| **Code** — namespaces, assemblies, project files, DI keys, log categories | `TBS` | `TBS.DataAccess.PostgreSQL`, `TBS.Services.CoreApi` |
| **Infrastructure** — databases, containers, users, topics, metric labels | `thebooksaver` / `tbs` | `thebooksaver_rt` (ClickHouse B), `tbs-postgres`, user `TBSUser01` |
| **Brand** — page titles, emails, transactional copy, domain, anything a user reads | `The Book Saver` | "Welcome to The Book Saver", `thebooksaver.com` |

`TBS` must **never** appear in user-facing output. If it shows up in a page title or an
email, that is a bug.

---

## 2. Project and namespace naming

Pattern: `TBS.<Area>.<Component>`, with `<Area>` omitted for foundational libraries that
everything depends on.

Assembly name, root namespace, and project file name are always identical. This is enforced
centrally in `Directory.Build.props` via `$(MSBuildProjectName)` rather than being declared
per project, so it cannot drift.

### Casing

`TBS` is written all-caps.

This is a **deliberate deviation** from the .NET Framework Design Guidelines, which
PascalCase acronyms of three or more letters (`Xml`, `Html`, `Uri`) and reserve all-caps for
two-letter ones (`IO`, `DB`). The conforming form would be `Tbs.Common`. All-caps was chosen
for consistency with the repository and solution name, and because `Tbs` reads poorly.

The deviation is confined to the `TBS` prefix itself. Everywhere else the guidelines apply
normally: `TBS.DataAccess.PostgreSQL`, not `TBS.DataAccess.POSTGRESQL`.

### The one exception

The solution file is named **`TBS.slnx`**, not `TBS.Solution.slnx` or similar, to match the
repository name. This is the single deliberate exception to the fully-qualified naming rule
and is not a precedent for anything else.

---

## 3. Folder layout

```
src/
  Common/        TBS.Common, TBS.Common.Http
  Foundation/    TBS.ServiceDefaults, TBS.Workers
  Libraries/     TBS.DataModel, TBS.FeedEngine,
				 TBS.DataAccess.{PostgreSQL,ClickHouse,Elastic}
  Services/      TBS.Services.{MerchantFeed,LakeProcessor,PriceCollector,
								Correlation,CorrelationSync,ElasticSync,CoreApi}
  Tools/         TBS.Tools.Migrator
  Web/           TBS.Web.{Contracts,DataAccess,Identity,Api,Migrations,Site}
  UI/            TBS.Monitor, TBS.Admin
tests/           mirrors src/ exactly, .Tests suffix
docs/
```

Two changes from the legacy layout, both agreed before porting:

- **`BHWeb/` becomes `src/Web/`.** The prefix was redundant once the namespace carries it.
- **`src/Foundation/` is new.** `TBS.ServiceDefaults` and `TBS.Workers` are the shared base
  that every service builds on. Keeping them visually distinct from ordinary libraries makes
  the dependency direction obvious.

`tests/` mirrors `src/` exactly, including the area folder: tests for
`src/Libraries/TBS.FeedEngine` live in `tests/Libraries/TBS.FeedEngine.Tests`.

---

## 4. Legacy name mapping

Full mapping from the old solution, for reference when porting.

| Legacy | New |
|---|---|
| `BHCommon` | `TBS.Common` |
| `BHCommon.Http` | `TBS.Common.Http` |
| `BHDataModel` | `TBS.DataModel` |
| `BHFeedEngine` | `TBS.FeedEngine` |
| `BHDataAccess.PostgreSQL` | `TBS.DataAccess.PostgreSQL` |
| `BHDataAccess.ClickHouse` | `TBS.DataAccess.ClickHouse` |
| `BHDataAccess.Elastic` | `TBS.DataAccess.Elastic` |
| `BHMerchantFeed` | `TBS.Services.MerchantFeed` |
| `BHLakeProcessor` | `TBS.Services.LakeProcessor` |
| `BHPriceCollector` | `TBS.Services.PriceCollector` |
| `BHCorrelation` | `TBS.Services.Correlation` |
| `BHCorrelationSync` | `TBS.Services.CorrelationSync` |
| `BHElasticSync` | `TBS.Services.ElasticSync` |
| `BHCoreApi` | `TBS.Services.CoreApi` |
| `BHMigrator` | `TBS.Tools.Migrator` |
| `BHWeb.Contracts` | `TBS.Web.Contracts` |
| `BHWeb.DataAccess` | `TBS.Web.DataAccess` |
| `BHWeb.Identity` | `TBS.Web.Identity` |
| `BHWeb.Api` | `TBS.Web.Api` |
| `BHWeb.Migrations` | `TBS.Web.Migrations` |
| `bhweb-frontend` (`bh-web`) | `TBS.Web.Site` |
| `BHCoreAdmin` | `TBS.Admin` |
| `BHMonitor` | `TBS.Monitor` |
| *(new)* | `TBS.ServiceDefaults` |
| *(new)* | `TBS.Workers` |

`BHCoreApi` is renamed to `TBS.Services.CoreApi` rather than `TBS.CoreApi` because it is a
service, not a library, and the legacy name obscured that. "Core" refers to core *products*,
not to a core framework layer.

### 4.1 Runtime identifiers

The original port renamed projects and namespaces but missed identifiers that
exist only as string literals. The compiler cannot find these, so they survived
until a later sweep. All are pre-launch renames with no live clients.

| Legacy | New | Where |
|---|---|---|
| `bh.auth` | `tbs.auth` | Authentication cookie |
| `bh_region` | `tbs_region` | Region cookie (ADR-0006) |
| `bh_consent` | `tbs_consent` | Client-readable consent mirror (ADR-0009) |
| `bh_cs` | `tbs_cs` | Server-authoritative consent cookie (ADR-0009) |
| `bh:country` | `tbs:country` | Claim type |
| `bh:currency` | `tbs:currency` | Claim type |
| `bh:merchants` | `tbs:merchants` | `MerchantDirectory` cache key |
| `bh.*` topics | `tbs.*` topics | Redpanda topic names |

`tbs_cs` was already correct in `ConsentService.cs`; ADR-0009 was the record that
had drifted. That is the failure mode to watch for with string identifiers - the
code and the decision record disagree, and nothing fails to compile.

Deliberately **not** renamed: the left-hand column of the mapping above, and the
legacy paths in `docs/audit-findings.md`. Those describe the BookHawk codebase as
it was, and rewriting them would make the audit describe a solution that never
existed.

---

## 5. Infrastructure naming

### PostgreSQL

Target server version is **PostgreSQL 18** (latest stable) for every PostgreSQL
database. The driver is Npgsql 10.x, the line released alongside .NET 10 and
PG 18. Npgsql 9 would connect, but only 10.x covers the newer server-side type
handling.

Three databases:

| Purpose | Database | User |
|---|---|---|
| Product / operational | `thebooksaver` | `TBSUser01` |
| User / web identity | `thebooksaver_users` | `tbsweb` *(unverified)* |
| OpenLibrary reference data | `thebooksaver_openlibrary` | `tbsol` *(unverified)* |

The operational role is **`TBSUser01`**, corrected against the running environment. This
table previously said `tbs`, which does not exist, and the error it produces -
`28P01: password authentication failed for user "tbs"` - looks like a wrong password rather
than a wrong username, so it costs real time to diagnose.

The other two roles are carried over from the original plan and have **not** been checked
against a live server. Treat them as intent, not fact, until someone confirms them.

> **Do not read this section as authoritative for connection strings.** Services take their
> connection strings from the environment, supplied by the compose files, which are the only
> record of what actually runs.

The OpenLibrary database is **new in the rebuild**. The legacy solution had no
such database, only the target columns waiting for one: `contributors.openlibrary_key`,
`viaf_id` and `isni`, all nullable and all unpopulated, described in
`M0026_CreateContributors` as awaiting "the OpenLibrary/VIAF anchoring pass".

Kept as a separate database rather than a schema inside `thebooksaver` because
it is bulk-imported third-party reference data with a different lifecycle: it is
replaced wholesale on import, must never be written by application code, and its
size should not affect backup or restore times for the operational database.

### Other stores

Note that **`thebooksaver_rt` is a ClickHouse database, not a PostgreSQL one.** The suffixed
name sits next to the PostgreSQL names in the summary table at the top of this document and
reads like a fourth PostgreSQL database; it is not. Pointing a PostgreSQL connection string
at it produces `3D000: database "thebooksaver_rt" does not exist`, which is accurate but
unhelpful. The PostgreSQL catalogue database is `thebooksaver`, unsuffixed.

| Legacy | New |
|---|---|
| `bookhawk` (ClickHouse A) | `thebooksaver` |
| `bookhawk_rt` (ClickHouse B) | `thebooksaver_rt` |
| `bookhawk` (Postgres, product) | `thebooksaver` |
| `bookhawk_users` | `thebooksaver_users` |
| `bookhawk_web` | folded into `thebooksaver_users` |
| *(new)* | `thebooksaver_openlibrary` |
| Postgres user `bh` | `TBSUser01` |
| Postgres user `bookhawk_web` | `tbsweb` *(unverified)* |
| Containers `bookhawk-*` | `tbs-*` |
| Prometheus label `cluster: bookhawk` | `cluster: thebooksaver` |
| Kafka topics `bh.*` | `tbs.*` |
| Kafka consumer group `bh-correlation-sync` | `tbs-correlation-sync` |
| Watermark keys `BHPriceCollector`, `BHElasticSync.Prices`, ... | `TBS.Services.PriceCollector`, ... |

Watermark keys are persisted values, not just identifiers. Because the databases are being
recreated from scratch there is no migration concern, but if that ever changes, renaming a
watermark key resets that service's position to zero and triggers a full re-scan.
