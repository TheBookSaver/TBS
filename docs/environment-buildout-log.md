# Environment build-out: decision log and status

Working record for the development / staging / production build-out. **Read this
first when resuming work on infrastructure or topology.** It captures decisions
that are settled, questions still open, and what has actually been done.

ADRs record *why* a decision was made and are stable. This file records *where we
are* and changes often. When a decision here becomes permanent, it moves into an
ADR and is referenced from here.

Last updated: 2026-09-04.

## Target environments

| Environment | Host | Notes |
|---|---|---|
| Development | Two physical developer machines | Full container stack each, no shared state |
| Staging | One Hetzner box | Two Docker networks mirroring the production split |
| Production | Two Hetzner boxes: **frontend box**, **backend box** | Named this way throughout; do not use "app/data" or "web/pipeline" |

Naming is fixed: **frontend box** and **backend box**.

### Current reality: one box until launch

The table above is the target. **Until public launch, roughly 4-5 months out,
staging and both production stacks run on a single machine** — 64 GB RAM,
4 x 16 TB enterprise HDD — separated by Docker networks rather than by hardware.

This is deliberate, not drift. The blast-radius containment ADR-0016 exists to
provide only protects live revenue traffic, and there is none yet. Buying three
boxes now would mean guessing at exactly the numbers this period produces
(Q3, Q7). Hardware is decided once the catalogue and its access patterns are
measurable.

Operating notes for the shared box:

- Each stack sets `STACK` to prefix container and network names. Docker requires
  container names to be unique per host, so without it the second stack simply
  fails to start. Each also needs its own `DATA_ROOT`, `VSWITCH_IP` and
  `HTTP_PORT`/`HTTPS_PORT`.
- A functional production-shaped stack fits in roughly 34 GB with the compose
  memory limits overridden downward. Staging adds ~15 GB, so it should be raised
  for release validation and taken down again rather than left running.
- **Sizes measured on this box extrapolate; latencies do not.** Q7 asks for bytes
  per `BookDocument`, which transfers fine. Any query-time or indexing-throughput
  figure taken on spinning disks must not be quoted as a production expectation.
- HDD suits the image pipeline and ClickHouse well, and Elasticsearch and
  PostgreSQL poorly. Expect slow search here and do not read anything into it.
- **Disk layout is now split by purpose, and the image array is not redundant.**
  Each 16 TB disk is partitioned 12 TB (images) + 4 TB (everything else). The
  four 12 TB partitions form a single RAID 0 array, 48 TB usable, per ADR-0029.

  This supersedes the earlier note here, which claimed RAID10 across the four
  disks gave "32 TB usable… comfortably covering the ~10 TB image commitment
  (ADR-0028) plus every database". That was wrong in three ways: the layout is
  not RAID10, the ~10 TB figure was already superseded within ADR-0028 itself by
  a measured projection of **~23.8 TB**, and the databases now draw on the
  separate 4 TB partitions rather than a shared pool.

  There is still no backup strategy, and RAID 0 removes redundancy rather than
  providing it, so **any single disk failure loses all 48 TB of covers**. That is
  accepted deliberately: covers are re-acquirable, and `covers.nginx.conf`
  degrades to placeholders rather than 404s. The cost is that re-acquisition is
  rate-limited per merchant and runs to months — see ADR-0029.

## Settled decisions

| # | Decision | Rationale | Recorded in |
|---|---|---|---|
| D1 | Production splits by **domain**, not by tier | A tier split puts every datastore on one host, so losing it loses everything | ADR-0016 |
| D2 | **ClickHouse B on the frontend box** | `IClickEventRepository` serves both the `/out` offer lookup and the click insert; co-locating keeps the revenue path on one box | ADR-0016 |
| D3 | **TBS.Services.ElasticSync on the frontend box** | Reads ClickHouse B, writes Elasticsearch — both frontend. On the backend box it would make two cross-box hops instead of one | ADR-0016 |
| D4 | **TBS.Services.CoreApi on the backend box** | Its administrative writes target the catalogue PostgreSQL and ClickHouse A; no visitor waits on its cross-box reads | ADR-0016 |
| D5 | **Hetzner vSwitch** for service traffic between boxes | Keeps traffic off public interfaces. A misconfiguration fails loudly (no connectivity) rather than silently (open port) | ADR-0016 |
| D6 | **WireGuard** for operator access only | TBS.Admin, TBS.Monitor, SSH, Grafana from developer machines | ADR-0016 |
| D7 | Developers work on **physical machines**, not Proxmox VMs | Removes a platform to learn; isolation is already provided by containers | ADR-0016 |
| D8 | Build once, push to `ghcr.io`, promote **the same digest** staging then production | The validated artefact and the deployed artefact must be identical | ADR-0016 (unchanged) |
| D9 | **SOPS with age**, decryption keys only on target hosts | Secrets versioned with the code that uses them, without being readable | ADR-0016 (unchanged) |
| D10 | Stateful containers use **host bind mounts**, never anonymous volumes | `docker compose down -v` destroys anonymous volumes and looks identical until it does | ADR-0016 (unchanged) |
| D11 | **Elasticsearch stays on the frontend box** | Not for latency — a vSwitch hop is ~0.3 ms against a 10–100 ms query. For availability: search is the primary visitor function, so moving it to the backend box would mean a backend outage takes the site down, destroying ADR-0016's "degrades freshness, not availability" property | ADR-0016 |
| D12 | Compose **memory limits are parameterised**, production values as defaults | Staging runs both compose files on one box; production sizing totals ~125 GB across the two, so a single hardcoded set cannot serve both | ADR-0016 |
| D13 | Cover images live on a **single RAID 0 array** across four 12 TB partitions, 48 TB usable | Satisfies the one-`StorageRoot` contract in `FileSystemCoverStore` with no code change and no symlink farm; ~50% utilisation against ADR-0028's measured ~23.8 TB leaves room for the n=12 sample being wrong and for WebP/AVIF. Accepts total array loss on any one disk failure | ADR-0029 |

## Open questions

| # | Question | Blocking | Notes |
|---|---|---|---|
| Q1 | Where does **pfSense on Proxmox** sit? | Security ADR | If it routes between the production boxes it is a throughput bottleneck and a single point of failure in the revenue path. If it guards only a separate environment, it is orthogonal. Unanswered. |
| Q2 | Elasticsearch **authentication and TLS** — both, auth only, or firewall alone? | Security ADR | vSwitch is an unencrypted VLAN, so service-level auth is doing real work. Recommendation: auth + TLS. Code cost is small (see below). |
| Q3 | **ClickHouse B write volume** from TBS.Services.PriceCollector | Provisioning | The heaviest cross-box link. Measure before sizing the vSwitch. The one input that could invalidate D2. |
| Q4 | Where does **CI** run? | Pipeline | No Proxmox host means no `ci-runner` VM. GitHub-hosted, or a runner on staging. Must not be either production box. |
| Q5 | Are `tbs.price-updates`, `tbs.product-updates`, `tbs.feed-ingested` vestigial? | Nothing, but affects how much Redpanda setup is warranted | Only `tbs.correlation-done` has a live producer and consumer. |
| Q6 | Should TBS.Admin get a **least-privilege PostgreSQL role**? | Security ADR | It holds direct catalogue credentials on a workstation. WireGuard fixes reachability, not credential exposure. |
| Q7 | **Elasticsearch index size per `BookDocument`** has never been measured | Provisioning | At a projected 100M products the index is somewhere between 50 and 150 GB, and that range is the difference between a 64 GB and a 128 GB frontend box. Compose now defaults to 64g/31g heap, which is provisional. Measure by indexing ~100k real products and extrapolating — an afternoon's work that de-risks a hardware purchase. Same discipline as Q3. |
| Q8 | Do the **staging box specifications** support both compose files? | Provisioning | Staging runs backend and frontend together. Production defaults total ~125 GB; staging must either override the limits downward or be sized accordingly. Q7 decides how far down is safe. |
| Q9 | **Which canonical domain**, and one TLD or several? | Launch, not build | Deferred deliberately. Nothing is blocked: the site reads `NEXT_PUBLIC_SITE_URL` (compose: `SITE_URL`), and the code falls back to `http://localhost:3000` for development only, so production must set it explicitly. See the note below before deciding. |

### Q9 background: TLDs and canonicalisation

The proposal considered was `.com`, `.ie`, `.eu` and `.co.uk`, each serving the
site, all canonical to `.com`. It is technically possible but self-defeating: a
canonical tag tells Google to index the target instead, so `.ie` would be crawled
and then dropped in favour of `.com` and would **essentially never appear in Irish
search results** - which is the main reason to own a `.ie` at all. That is the
cost of four domains for the search visibility of one.

Making `.ie` genuinely rank in Ireland requires the opposite arrangement: each
TLD self-canonical, tied together with `hreflang`. ADR-0006 explicitly rejected
that ("No country segment, no `hreflang`, no locale subdomains"), and at ~100M
products four TLDs means ~400M URLs on a site Google already cannot crawl in
full - see the crawl-budget reasoning in ADR-0028's notes.

What ADR-0006 already provides is the substance: region personalisation from a
CDN country header plus the `tbs_region` cookie, so Irish visitors get EUR, Irish
merchants and Irish shipping on a single canonical URL. The TLD would be a
cosmetic layer on top of that.

**Recommendation on record:** one canonical domain, with `.ie`, `.co.uk` and
`.eu` registered defensively and 301-redirected to it. Prefer `.com` as the
primary even for an Ireland-first launch, because `.eu` and `.co.uk` are already
anticipated and migrating `.ie` to `.com` later is a full domain migration with a
real ranking dip, whereas launching on `.com` costs only a slight local trust
signal. `.ie` also carries registration restrictions.

Choosing to serve multiple TLDs would supersede ADR-0006 and needs its own ADR
rather than a configuration change.

## Known defects found during this work

**`MerchantDirectory` / `/out` — empty-cache 404s every redirect. FIXED
2026-09-04.** `MerchantDirectory.GetAllAsync` returned an empty dictionary when
its load failed, and `OutController` returns `NotFound()` for a merchant absent
from that dictionary — so a failed load 404'd every affiliate redirect. Now
retains a last-good copy under a separate never-evicted cache key and serves it
stale on refresh failure, logging at `Warning`. Only a first-ever load failure
returns empty, which logs at `Error`. The service is registered `Scoped`, so the
fallback had to live in `IMemoryCache`, not an instance field.

**TBS.Services.CoreApi — unregistered dependency. FIXED 2026-09-04 by deletion.**
`TBS.Services.CoreApi/Controllers/OutController.cs` took `IClickEventRepository`, which
`Program.cs` never registered, so that endpoint threw on DI resolution. It was a
second, older implementation of the affiliate redirect: the live one is
TBS.Web.Api's, which nginx routes, `schema.d.ts` exposes, `robots.ts` disallows
and TBS.Web.Api's `ProductsController` generates links for. Nothing referenced
TBS.Services.CoreApi's.

Deleted rather than wired up. Registering it would have put a ClickHouse B client
on the backend box, creating a cross-box link on a duplicated revenue path. A
comparison first confirmed TBS.Web.Api's version is strictly better: it gates the
analytics session id on consent (PECR), drains clicks through the bounded
`ClickTrackingQueue` rather than a fire-and-forget `Task.Run`, uses the
weekly-salt-epoch `IpHasher`, and captures `userId`. TBS.Services.CoreApi stays
backend-local.

## Pass A findings — complete read of the six pipeline workers (2026-09-04)

Every `Worker.cs` and `Program.cs` under `src/Services` read end to end, plus
`BookIndexRepository`. This replaces earlier inference from configuration.

### DEFECT: the metadata sync erases price fields in Elasticsearch

`TBS.Services.ElasticSync.RunOnceAsync` calls `BulkUpsertAsync`, which uses
`IndexManyAsync` — a **full-document index operation**. `ToDocument(CoreProduct)`
populates only `Id`, `Name`, `Barcode`, `Brand`, `Category`, `ProductType`. It
does not populate `MinPrice`, `PriceChange` or `PriceUpdatedAt`.

So every time a `core_products.updated_at` moves, the whole document is replaced
and the three price fields are wiped.

`BulkUpdatePricesAsync` is correctly a partial `BulkUpdateOperation`, and its
comment — "only the price fields are sent, so the metadata sync path's
title/brand/category values are preserved" — shows the author considered
price-clobbering-metadata but not metadata-clobbering-price.

**Impact.** Elasticsearch is the only source for sorting and filtering
(ADR-0005), so an affected book sorts and filters as though it has no price.
Recovery is partial: `RunPriceSyncAsync` only processes products whose minimum
price changed after its watermark, so a book with stable pricing stays wiped
indefinitely. Both paths run in the same cycle, metadata first.

**Fix options.** Make `BulkUpsertAsync` a partial update over the metadata fields
only (symmetric with the price path), or have `ToDocument` read and carry forward
the existing price values. The first is cleaner and cheaper.

### DEFECT: TBS.Services.PriceCollector can double-insert price entries

`RunOnceAsync` performs two scans per cycle: new ingestions that are already
correlated, and newly correlated products. A product that is **both** newly
ingested and newly correlated in the same cycle appears in both result sets and
is inserted twice, with identical `recorded_at` (both derive from `IngestedAt`).

`price_entries` is a plain `MergeTree` with no deduplication, so the duplicate
persists. Minimum-price reads are unaffected, but click-time price history and
any per-observation analytics are double-counted.

The correlation watermark also advances using `max(IngestedAt)` as a proxy for
`mapped_at`, documented in-source as safe because `IngestedAt <= mapped_at`. It
is safe in the no-loss direction, but it means the scan re-reads rows on later
cycles, which compounds the duplication above.

### RISK: health endpoints report healthy unconditionally

Every worker registers `builder.Services.AddHealthChecks()` with the actual
checks commented out (`.AddNpgsql(...)`, `.AddClickHouse(...)`). `/health`
therefore returns Healthy whether or not the service can reach any datastore.

Directly relevant to the build-out: compose healthchecks, and any load-balancer
or monitoring check built on `/health`, will be meaningless. A worker that cannot
reach PostgreSQL will report healthy while processing nothing. TBS.Services.CoreApi is the
only service with a real check (`AddNpgSql`).

### DESIGN QUESTION: CreateNew is the correlation fallback

In `TBS.Services.Correlation.RunOnceAsync`, any listing that no algorithm could resolve
falls through to `CorrelationDecisionType.CreateNew` — a new `CoreProduct` row.
`Queue` (leave for an operator) exists but is only reached when an algorithm
explicitly returns it.

The consequence is that an unrecognised book creates a new canonical product
rather than waiting for review, so imperfect fuzzy matching produces catalogue
duplicates rather than an operator queue. That may be deliberate — an operator
queue that grows faster than it is worked is its own problem — but it is worth
confirming rather than discovering through duplicate product pages.

### Type boundary: CoreProductId is int in PostgreSQL, long in ClickHouse

`CorrelationDoneMessage.CoreProductId` and `MerchantProductListing.CoreProductId`
are `int`; `PriceEntry`, `ClickEvent` and `ProductCoreMapping` are `long`;
ClickHouse columns are `Int64`; `BookDocument.Id` is `int` and the price query
narrows with `toInt32(core_product_id)`. Consistent in practice at current scale,
but the widening and narrowing are implicit and undocumented.

### Confirmed correct

- Stage ordering in `architecture/overview.md` is accurate.
- TBS.Services.LakeProcessor writes PostgreSQL only; TBS.Services.Correlation touches no ClickHouse;
  TBS.Services.PriceCollector is the sole ClickHouse B writer.
- TBS.Services.CorrelationSync's dual path (Redpanda consumer plus 5-minute catch-up with a
  deliberate 5-second watermark overlap) is sound belt-and-braces design.
- Per-merchant failure isolation in TBS.Services.MerchantFeed and TBS.Services.LakeProcessor is
  consistent and well logged.

### Consequence for the TBS.Services.ElasticSync split

The split is **safe on the Elasticsearch side**: the two paths already use
different operations against different field sets, so two processes would not
contend the way a shared full-document write would. That holds only once the
`BulkUpsertAsync` defect above is fixed — today the metadata path clobbers price
fields whether it runs in one process or two.

Order of work: fix `BulkUpsertAsync` first, then split.



**Two competing ClickHouse schema directories.** This is the root of several
issues below.

| Directory | Applied? | Contents |
|---|---|---|
| `docker/sql/clickhouse-{a,b}/` | **Yes** - mounted at `/docker-entrypoint-initdb.d` by `docker/docker-compose.yml` | Consolidated `01-schema.sql` per cluster |
| `sql/clickhouse-{a,b}/` | **No** - nothing mounts or runs these | Numbered migrations `001`-`004`, plus `_scratch_search_test.sql` |

The root-level `sql/` set appears to be the earlier design, consolidated into
`docker/sql/` at some point. The consolidation was lossy, and the two now
disagree. Nothing applies the numbered set, so **`sql/` is dead code that reads
as authoritative** - `MerchantSummaryDto` and `MerchantsController` both cite it
in comments as though it were live.

Specific divergences:

- **`merchants_dict`** (`sql/clickhouse-b/002_merchants_dict.sql`) is a
  ClickHouse `DICTIONARY` sourced live from PostgreSQL `merchants`, refreshing
  every 5-10 minutes, exposing `name`, `slogan`, `website_url`, `logo_url` via
  `dictGet`. It is absent from `docker/sql/`, so it does not exist at runtime and
  no code calls `dictGet`. **Relevant to topology:** if activated, ClickHouse B
  on the frontend box would pull from the catalogue PostgreSQL on the backend box
  directly, adding a cross-box link and embedding database credentials in
  ClickHouse DDL. The file currently contains a hardcoded password.
- **`click_events` is defined twice, incompatibly.** `004_click_events.sql` has
  `PARTITION BY toYYYYMM(clicked_at)`, `TTL 24 MONTH`,
  `ORDER BY (core_product_id, merchant_id, clicked_at)` and
  `currency DEFAULT 'TRY'`. The `docker/sql` version has no partition, no TTL,
  `ORDER BY (clicked_at, merchant_id, core_product_id)` and `DEFAULT 'GBP'`. Each
  file documents a *different* dominant query. `CREATE TABLE IF NOT EXISTS` means
  whichever ran first silently wins.
- **`currency DEFAULT 'TRY'`** in the unapplied `004` is almost certainly a
  leftover from another project. Every other default in the applied schema is
  `GBP`.
- **ClickHouse B `merchant_products`** was carried into `docker/sql` but nothing
  writes it. `ProductOfferRepository` explicitly avoids joining it because "its
  presence in the `thebooksaver_rt` database is not guaranteed". **Dropped
  2026-09-04.**
- **Three Redpanda topics** (`tbs.price-updates`, `tbs.product-updates`,
  `tbs.feed-ingested`) have no producer or consumer. Only `tbs.correlation-done`
  is live.
- **Full-rescan cycles** in TBS.Services.MerchantFeed and TBS.Services.LakeProcessor, both flagged
  in-source as revisit-when-volume-demands.

## Elasticsearch security — scope of the change

Assessed while considering Q2.

- **Code:** one file. `TBS.DataAccess.Elastic/ElasticClientFactory.cs` builds the
  only client, shared by TBS.Web.Api, TBS.Services.ElasticSync and TBS.Services.CoreApi. Adding
  authentication is a few lines plus config keys.
- **Web UI: no impact at all.** The browser never talks to Elasticsearch — only
  `TBS.Web.Api` does, per the BFF pattern in ADR-0002. No credentials client-side,
  no CORS, no `schema.d.ts` regeneration.
- **Real cost is operational:** container config, certificate generation and
  renewal for TLS, secrets into SOPS, authenticated healthchecks, and keeping
  developer machines identical to production so the difference cannot hide bugs.

## Traps recorded so far

- **vSwitch requires MTU 1400.** At 1500, small packets pass and large ones are
  silently dropped — presenting as intermittently failing ClickHouse batch
  inserts, not as a connection error.
- **`appsettings.json` overstates coupling.** Several services declare
  connection strings for stores they never use. Derive firewall rules from
  `service-dependency-map.md`, not from configuration.
- **Staging cannot be production-shaped** on one box. It compensates with two
  Docker networks mirroring the split, so a service reaching a peer it should not
  reach fails there rather than in production.
- **No high availability.** One box each. This buys blast-radius containment
  only, and should not be described otherwise.

## Progress

- [x] Service-to-datastore dependency map — `service-dependency-map.md`
- [x] End-to-end architecture diagram — `architecture/overview.md`
- [x] ClickHouse B placement decided (D2)
- [x] TBS.Services.CoreApi / TBS.Admin placement decided (D4, D6)
- [x] ADR-0016 revised to the two-box domain split
- [ ] Security and networking ADR — blocked on Q1, Q2
- [ ] Backup and restore ADR
- [ ] Split `docker-compose.prod.yml` into per-box compose files
- [ ] SOPS with age workflow and encrypted per-environment secrets
- [ ] Developer machine setup documentation
- [ ] Staging box with mirrored dual Docker networks
- [ ] GitHub Actions build-once / promote-by-digest pipeline
- [ ] Backend box provisioning
- [ ] Frontend box provisioning
- [x] `MerchantDirectory` stale-cache fix
- [x] ClickHouse B schema repaired: truncated `click_events` completed, unused
      `merchant_products` dropped, `core_product_id` aligned to `Int64`,
      monthly partitions and 24-month TTL added
- [x] Unapplied `sql/` directory deleted
- [x] TBS.Services.CoreApi duplicate `OutController` deleted
- [ ] Staging validation, then production cutover

## Corrections made to earlier analysis

Recorded so the same mistakes are not repeated.

1. The first architecture diagram was **inferred from configuration** rather than
   read from the `Worker` implementations, and was wrong in three places:
   TBS.Services.LakeProcessor was shown writing to ClickHouse (it writes to PostgreSQL),
   TBS.Services.Correlation was shown reading ClickHouse (it touches none), and ClickHouse B
   was shown with multiple writers (only TBS.Services.PriceCollector writes it).
   **Read the workers, not the connection strings.**
2. Elasticsearch's missing authentication was first called a hard blocker, then
   downgraded when WireGuard was proposed for all traffic, then restored to
   significant when WireGuard was scoped to operator access and vSwitch — which
   is unencrypted — became the service transport.
3. TBS.Services.CoreApi was recorded as reading ClickHouse A and B and Elasticsearch, taken
   from its `.csproj` references and `appsettings.json`. Its `Program.cs`
   registers only `IMerchantRepository`. It crosses no box boundary. This
   removed a fourth cross-box link that never existed — again from trusting
   configuration over registration.
