# Service dependency map

Reference for deployment topology decisions. Records which datastore each
service talks to, and in which direction. Companion to ADR-0016.

Derived from `csproj` references, `appsettings.json`, `Program.cs` DI
registrations and `docker/docker-compose.yml`. Entries marked *unverified* were
inferred from configuration rather than confirmed against a live request — see
"Confidence" at the end.

## Datastores

| Store | Database | Production box | Purpose |
|---|---|---|---|
| PostgreSQL (catalogue) | `thebooksaver` | backend | Merchants, feeds, core products, watermarks |
| PostgreSQL (users) | `thebooksaver_users` | frontend | Identity, wishlists, consent (`identity.*`, `web.*`) |
| ClickHouse A | `thebooksaver` | backend | Raw feed and catalogue analytics |
| ClickHouse B | `thebooksaver_rt` | **frontend** | `price_entries`, `click_events` |
| Elasticsearch | `books` index | frontend | The only source for search, filter, sort, facet, paging |
| Redpanda | — | backend | Correlation pipeline messaging |

ClickHouse B sits on the frontend box deliberately. See ADR-0016 and
"Cross-box links" below.

## Services

Direction is relative to the service: **R** reads, **W** writes.

| Service | Box | Catalogue PG | Users PG | CH A | CH B | Elastic | Redpanda | External HTTP |
|---|---|---|---|---|---|---|---|---|
| TBS.Tools.Migrator | backend | W (schema) | | | | | | |
| TBS.Services.MerchantFeed | backend | R (merchants, feeds) | | W (`merchant_products`) | | | | Merchant feeds |
| TBS.Services.LakeProcessor | backend | R (rules) + W (`merchant_product_listings`) | | R (raw) | | | | |
| TBS.Services.PriceCollector | backend | R/W (2 watermarks) | | R (JOIN `product_core_mapping`) | W (`price_entries`) | | | |
| TBS.Services.Correlation | backend | R/W (`core_products`, listings) | | | | | W `tbs.correlation-done` | |
| TBS.Services.CorrelationSync | backend | R (catch-up) + R/W (watermark) | | W (`product_core_mapping`) | | | R `tbs.correlation-done` | |
| TBS.Services.ElasticSync | **frontend** | R (`core_products`, watermark) | | | R (`price_entries`) | W | | |
| TBS.Services.CoreApi | backend | R (merchants) | | | | | | |
| TBS.Web.Api | frontend | R (merchants, cached) | R/W | | R/W | R | | Frankfurter FX |
| TBS.Web.Site (Next.js) | frontend | | | | | | | TBS.Web.Api |
| TBS.Web.Migrations | frontend | | W (schema) | | | | | |
| TBS.Admin | developer machine (WireGuard) | R/W | | | | | | TBS.Services.CoreApi |
| TBS.Monitor | developer machine (WireGuard) | | | | | | | TBS.Services.CoreApi |

**ClickHouse B has exactly one writer in the pipeline: TBS.Services.PriceCollector.**
TBS.Services.LakeProcessor writes to the curated PostgreSQL table, not to ClickHouse, and
TBS.Services.Correlation touches no ClickHouse at all. The full stage-by-stage flow is in
`architecture/overview.md`.

TBS.Services.CoreApi sits on the backend box. Its `Program.cs` registers only
`IMerchantRepository` (catalogue PostgreSQL) — no Elasticsearch client and no
ClickHouse B factory — so it is entirely backend-local and crosses no boundary.

Its `OutController`, an older duplicate of TBS.Web.Api's affiliate redirect with an
unregistered `IClickEventRepository`, was deleted on 2026-09-04. **There is one
`/out` implementation, in TBS.Web.Api.** A second one must not reappear on the
backend box: it would both duplicate the revenue path and drag a ClickHouse B
client across the boundary.

TBS.Admin and TBS.Monitor run on developer workstations and reach production
over **WireGuard**. TBS.Admin connects to the catalogue PostgreSQL directly as
well as through TBS.Services.CoreApi, so the database must be reachable on the WireGuard
interface — never on a public one.

## Cross-box links

With ClickHouse B on the frontend box, three links cross the boundary, and none
is on a visitor request path.

| Link | From | To | Path | Failure behaviour |
|---|---|---|---|---|
| 1 | TBS.Services.PriceCollector (backend) | ClickHouse B (frontend) | Batch `price_entries` insert | Retryable; watermarks prevent loss. Heaviest link. |
| 2 | TBS.Services.ElasticSync (frontend) | catalogue PG (backend) | Background, watermark-driven | Sync stalls; index serves last-known data |
| 3 | TBS.Web.Api (frontend) | catalogue PG (backend) | `MerchantDirectory`, 10-minute cache | See warning below |

There are only three. TBS.Services.CoreApi crosses no boundary.

Service traffic between the boxes travels over a Hetzner **vSwitch**. Operator
access (TBS.Admin, TBS.Monitor, SSH, Grafana) travels over **WireGuard**. No
datastore listens on a public interface on either box.

**The request path stays on one box.** `/out` resolves the offer and records the
click through `IClickEventRepository`, which is ClickHouse B. Product pages read
Elasticsearch and ClickHouse B. Sessions and wishlists read the user database.
All of these are frontend-local, so a backend box outage degrades data freshness
rather than availability.

### Warning: link 3 has a failure mode that breaks `/out`

`MerchantDirectory.GetAllAsync` catches load failures and returns an **empty**
dictionary. Its comment justifies this for product pages, where missing merchant
names are degraded but usable. It does not hold for `OutController`, which
returns `NotFound()` when the merchant is not in that dictionary — so a failed
merchant load 404s every affiliate redirect until the next successful refresh.

Today that requires a local PostgreSQL outage. Once the catalogue database is
cross-box, it requires one ten-minutely query to fail. The cache does not retain
a stale-but-good copy to fall back on.

This is a defect independent of the topology, but the topology raises its
likelihood. Tracked as a separate fix.

## Redpanda topics

| Topic | Producer | Consumer |
|---|---|---|
| `tbs.correlation-done` | TBS.Services.Correlation | TBS.Services.CorrelationSync |
| `tbs.price-updates` | TBS.Services.CorrelationSync *(unverified)* | None found |
| `tbs.product-updates` | None found | None found |
| `tbs.feed-ingested` | None found | None found |

Three of the four topics declared in `TBS.DataModel/Messaging/Topics.cs` have no
discoverable consumer. TBS.Services.ElasticSync is watermark-driven from PostgreSQL and
ClickHouse, not Kafka-driven, despite `tbs.price-updates` and
`tbs.product-updates` appearing to be intended for it. Either the topics are
vestigial or an intended migration was left unfinished. Unresolved, and out of
scope for the environment build-out — but Redpanda's placement on the backend
box should not be read as evidence that it is load-bearing.

## Confidence

Verified by reading source: the `Worker` implementations of TBS.Services.MerchantFeed,
TBS.Services.LakeProcessor, TBS.Services.Correlation, TBS.Services.CorrelationSync, TBS.Services.PriceCollector and
TBS.Services.ElasticSync; plus `OutController`, `MerchantDirectory`,
`IClickEventRepository`, `ElasticClientFactory`, `TBS.Web.Api/appsettings.json`
and `docker-compose.prod.yml`.

Not yet verified: ClickHouse table definitions against `docker/sql/`,
TBS.Services.CoreApi's controller-level datastore usage, and the `tbs.price-updates`
producer.

Several services list connection strings for stores they do not use —
`Elasticsearch` and `Redpanda` in TBS.Services.MerchantFeed, `ClickHouseB` in
TBS.Services.CorrelationSync. **Do not derive firewall rules from `appsettings.json`**; it
overstates coupling. Use the table above.

No automated tests exist. Nothing in this document has been confirmed against a
running two-box deployment.
