# End-to-end walkthrough: a feed on your screen

Two ways to follow a Google Shopping feed through TBS. The first proves the
code fits together and takes under a second. The second puts a book in a
browser and takes rather longer.

## 1. The walking-skeleton test (no Docker)

```powershell
dotnet test tests/EndToEnd/TBS.EndToEnd.Tests
```

19 tests, ~370 ms, no containers. Only the two I/O edges are faked — where the
bytes come from (`IFeedSource`) and where configuration comes from (the
PostgreSQL repositories). The provider, `PagedFeedReader`, `XmlFeedParser` and
`FieldMappings` are all the real thing.

| File | Covers |
|---|---|
| `FeedIngestionTests` | XML → `MerchantProduct`: field mapping, price/currency splitting, `g:product_detail` capture, paging termination |
| `FeedStorageTests` | Batching into the `IMerchantProductRepository` contract, including the trailing partial batch |
| `DisplayContractTests` | Projection into the `TBS.Web.Contracts` DTOs the frontend consumes |

The schema in `FeedConfiguration` is copied verbatim from
`M0006_UpdateFeedSchemaFieldMappings`. A test that parsed a conveniently
invented schema would prove nothing about production.

## 2. The Docker path (a book in a browser)

### What runs

Datastores from `docker-compose.yml`, application tier from
`docker-compose.local.yml`. The latter exists because
`docker-compose.backend.yml` and `.frontend.yml` pin every service to a
published `ghcr.io` image **digest** — correct for production per ADR-0016, and
useless locally, where the point is to run the working tree.

```
feed-fixture ──> merchant-feed ──> ClickHouse A ──> correlation ──> PostgreSQL
										  │                              │
								   price-collector ──> ClickHouse B <────┘
															 │
													   elastic-sync
															 │
													   Elasticsearch
															 │
									web-site ──> web-api ────┘
```

`feed-fixture` is an nginx container serving `docker/fixtures/feed/feed.xml`.
The feed is fetched over HTTP on purpose: mounting the file into the worker
would leave the entire fetch path — URL building, status handling, retries —
untested.

### Prerequisites

Create `.env` from `.env.example`. The compose files use
`${POSTGRES_PASSWORD:?...}`, so a missing value fails fast rather than starting
with a silent default. For this walkthrough you need at least:

```
POSTGRES_PASSWORD=
POSTGRES_USERS_PASSWORD=
POSTGRES_OPENLIBRARY_PASSWORD=
CLICKHOUSE_A_PASSWORD=
CLICKHOUSE_B_PASSWORD=
CLICK_TRACKING_IP_HASH_SECRET=
```

Budget roughly 6 GB of RAM. Elasticsearch alone is capped at 512 MB heap and
wants more resident.

### Steps

```powershell
# 1. Datastores first, and let them become healthy.
docker compose -f docker-compose.yml up -d
docker compose -f docker-compose.yml ps

# 2. Schema. Profile-guarded so a routine `up` can never migrate.
docker compose -f docker-compose.yml -f docker-compose.local.yml --profile migrate run --rm migrator
docker compose -f docker-compose.yml -f docker-compose.local.yml --profile migrate run --rm web-migrations

# 3. The demo merchant and feed.
docker compose -f docker-compose.yml exec -T postgres psql -U tbs -d thebooksaver < scripts/seed_local_demo_feed.sql

# 4. The application tier.
docker compose -f docker-compose.yml -f docker-compose.local.yml up -d --build
```

Then open **http://localhost:8090**. The API is on **http://localhost:8080** so
you can tell a data problem from a rendering one.

Workers poll every 15 seconds here, so allow a minute or two for a book to
travel the whole chain.

### Following the data

Check each hop rather than guessing which one failed:

```powershell
# Did the feed get read?
docker compose -f docker-compose.yml -f docker-compose.local.yml logs merchant-feed

# Did rows land in ClickHouse A?
curl "http://localhost:8123/?query=SELECT count() FROM thebooksaver.merchant_products"

# Did anything reach the search index?
curl "http://localhost:9200/_cat/indices?v"

# Does the API have a book to serve?
curl "http://localhost:8080/api/search?q=pragmatic"
```

### Honest expectations

The in-memory test is proven; this path is not. It is assembled from the
production compose files and the configuration contract in
`docs/configuration.md`, but it has **not been run end to end**, and the
correlation and indexing stages have no automated coverage anywhere in the
repository. Expect to iterate.

Two things most likely to need adjustment:

- **`scripts/seed_local_demo_feed.sql`** — the `merchants` and `merchant_feeds`
  column lists were derived from the domain models rather than read from every
  migration. If an insert fails on an unknown column, that is why.
- **Correlation.** A `MerchantProduct` only becomes a searchable book after
  correlation promotes it to a `CoreProduct`. That stage has its own settings
  and thresholds, and an unconfigured algorithm will leave ClickHouse A full and
  Elasticsearch empty.

### A configuration defect worth knowing about

While assembling this, two environment variables in
`docker-compose.frontend.yml` turned out to name settings the code never reads:

| Compose sets | Code reads | Consequence |
|---|---|---|
| `ConnectionStrings__Elasticsearch` | `Elasticsearch:Url` (`ElasticClientFactory.cs:12`) | Silently falls back to `http://localhost:9200` |
| `ConnectionStrings__PostgreSQLUsers` | `ConnectionStrings:UsersDb` (`IdentityServiceCollectionExtensions.cs:30`) | Throws `Connection string 'UsersDb' not found.` at startup |

`docker-compose.local.yml` uses the names the code actually reads.
**`docker-compose.frontend.yml` has not been changed** — it governs production
and staging, and correcting it deserves its own deliberate change.
