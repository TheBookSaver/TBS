# End-to-end walkthrough: a feed on your screen

Two ways to follow a Google Shopping feed through TBS. The first proves the code
fits together and takes under a second. The second puts books in a browser with
competing merchant offers, and takes rather longer.

## 1. The walking-skeleton test (no Docker)

```powershell
dotnet test tests/EndToEnd/TBS.EndToEnd.Tests
```

19 tests, well under a second, no containers. Only the two I/O edges are faked —
where the bytes come from (`IFeedSource`) and where configuration comes from (the
PostgreSQL repositories). The provider, `PagedFeedReader`, `XmlFeedParser` and
`FieldMappings` are all the real thing.

| File | Covers |
|---|---|
| `FeedIngestionTests` | XML to `MerchantProduct`: field mapping, price/currency splitting, `g:product_detail` capture, paging termination |
| `FeedStorageTests` | Batching into the `IMerchantProductRepository` contract, including the trailing partial batch |
| `DisplayContractTests` | Projection into the `TBS.Web.Contracts` DTOs the frontend consumes |

The schema in `FeedConfiguration` mirrors **M0021_FixGoogleShoppingSchema**, which
is what the database actually holds — not M0006, which it supersedes. Asserting
against the superseded mapping would make the suite agree with itself while
disagreeing with production.

## 2. The Docker path

### Prerequisites

**Create `.env` first.** It is gitignored, so a fresh clone does not have one and
the stack will fail fast rather than start with silent defaults. For the
prototype every value is the same:

```powershell
@('POSTGRES_PASSWORD','POSTGRES_USERS_PASSWORD','POSTGRES_OPENLIBRARY_PASSWORD',
  'CLICKHOUSE_A_PASSWORD','CLICKHOUSE_B_PASSWORD','TBS_API_KEY',
  'CLICK_TRACKING_IP_HASH_SECRET','GRAFANA_ADMIN_PASSWORD') |
  ForEach-Object { "$_=TBSUser01" } | Set-Content .env -Encoding ascii
```

This is a throwaway development environment. Staging and production use distinct
SOPS-managed secrets (ADR-0016), and nothing here should ever reach them.

Budget roughly 6 GB of RAM. Elasticsearch alone is capped at a 512 MB heap and
wants more resident.

### What runs

Datastores come from `docker-compose.yml`; the application tier from
`docker-compose.local.yml`. The latter exists because
`docker-compose.backend.yml` and `.frontend.yml` pin every service to a published
`ghcr.io` image **digest** — correct for production per ADR-0016, and useless
locally, where the point is to run the working tree.

```
feed-fixture --> merchant-feed --> ClickHouse A --> lake-processor --> PostgreSQL
																		  |
																	 correlation
																		  |
						Elasticsearch <-- elastic-sync <-- ClickHouse B <-+
							  |                                  ^
							  |                            price-collector
							  v
						  web-api --> web-site
```

`feed-fixture` is an nginx container serving `docker/fixtures/feed/*.xml`. The
feed is fetched over HTTP on purpose: mounting the files into the worker would
leave the entire fetch path — URL building, status handling, retries — untested.

### Steps

Order matters in two places, both called out below.

```powershell
# 1. Datastores, and let them become healthy before going further.
docker compose -f docker-compose.yml up -d
docker compose -f docker-compose.yml ps

# 2. Catalogue schema. Profile-guarded so a routine `up` can never migrate.
docker compose -f docker-compose.yml -f docker-compose.local.yml --profile migrate run --rm migrator

# 3. Generate the book corpus: 3 merchants x 1000 shared ISBNs.
pwsh scripts/generate_test_feeds.ps1 -Count 1000

# 4. Seed the merchants and their feeds.
Get-Content scripts/seed_local_demo_feeds.sql -Raw |
  docker compose -f docker-compose.yml exec -T postgres psql -U TBSUser01 -d thebooksaver

# 5. Application tier. Build SEQUENTIALLY - see the warning below.
docker compose -f docker-compose.yml -f docker-compose.local.yml up -d --build

# 6. ONLY NOW the identity/web schema. web-api must already be running:
#    it creates the identity.* tables via EF on startup, and this runner
#    depends on them. Run earlier and it waits 30 attempts, then aborts with
#    "identity.users does not exist in the target database".
docker compose -f docker-compose.yml -f docker-compose.local.yml --profile migrate run --rm web-migrations
```

Then open **http://localhost:8090**. The API is on **http://localhost:8080**, so
you can tell a data problem from a rendering one.

Workers poll every 15 seconds here, and the chain has five hops, so allow a few
minutes before concluding something is broken.

> **Do not build all services at once.** Six simultaneous .NET image builds have
> been observed wedging the Docker Desktop engine on Windows, after which every
> `docker` command returns `500 Internal Server Error` and the only recovery is
> restarting Docker Desktop. Build one service at a time if `up --build` struggles.

### Following the data

Check each hop rather than guessing which one failed.

```powershell
# Did the feed get read?
docker logs tbs-merchant-feed --tail 5

# Raw rows, per merchant?
docker exec tbs-clickhouse-a clickhouse-client --password TBSUser01 --query "SELECT merchant_id, uniqExact(external_id) FROM thebooksaver.merchant_products GROUP BY merchant_id"

# Promoted and correlated?
docker compose -f docker-compose.yml exec -T postgres psql -U TBSUser01 -d thebooksaver -c "SELECT count(*) FROM core_products;"

# Prices? This is the stage that most often sits at zero.
docker exec tbs-clickhouse-b clickhouse-client --password TBSUser01 --query "SELECT count() FROM thebooksaver_rt.price_entries"

# Indexed for search?
curl "http://localhost:9200/_cat/indices?v"

# A book with competing offers, straight from the API:
curl "http://localhost:8080/api/products/20"
```

**`lake-processor` is not optional.** Correlation reads candidates from
PostgreSQL and nothing else puts them there. Leave it out and ClickHouse A fills
up while the catalogue stays empty, which looks like a correlation bug and is not.

### Known issues

Recorded here because each one cost real diagnostic time.

| Symptom | Cause |
|---|---|
| Prices are 100x too high (92.88 stored as 9288) | Decimal scale dropped on the ClickHouse write path. **Open — the numbers on the site are wrong.** |
| Book page renders no merchant names though the API returns offers | Under investigation; likely ISR cache or an `OfferTable` binding |
| ClickHouse `Up` but unhealthy, nothing bound to 8123 | Stock config listens on `::`; Docker Desktop has IPv6 disabled. Fixed by `docker/config/clickhouse/listen-ipv4.xml` and a `127.0.0.1` health check |
| `correlation` logs `Cannot load library libgssapi_krb5.so.2` | Npgsql probes for Kerberos GSSAPI, absent from the runtime image. Non-fatal noise |
| `correlation` logs `Message timed out` for Kafka | At-least-once delivery degrading to the catch-up scan, per ADR-0027 |
| `LakeProcessor` logs "Promoted N merchant product listings to PostgreSQL" | Misleading: there is no `merchant_product_listings` table; rows land in `merchant_products` |

### A configuration defect in the production compose

Two environment variables in `docker-compose.frontend.yml` name settings the code
never reads:

| Compose sets | Code reads | Consequence |
|---|---|---|
| `ConnectionStrings__Elasticsearch` | `Elasticsearch:Url` (`ElasticClientFactory.cs:12`) | Silently falls back to `http://localhost:9200` |
| `ConnectionStrings__PostgreSQLUsers` | `ConnectionStrings:UsersDb` (`IdentityServiceCollectionExtensions.cs:30`) | Throws `Connection string 'UsersDb' not found.` at startup |

`docker-compose.local.yml` uses the names the code actually reads.
**`docker-compose.frontend.yml` has deliberately not been changed** — it governs
production and staging, and correcting it deserves its own reviewed change.
