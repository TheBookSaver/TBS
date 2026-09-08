# Architecture overview: feed to Web UI

End-to-end view of every running component and the data flow between them, from
merchant feed ingestion to a page rendered for a visitor.

Companion to `service-dependency-map.md` (tabular reference) and ADR-0016 (host
placement). Box placement reflects ADR-0016: **backend box** for ingestion and
the catalogue, **frontend box** for the public web tier.

**Verified against the `Worker` implementations**, not inferred from
configuration. See Confidence at the end.

## The shape of the pipeline

The one thing to understand before reading the diagram: **data crosses between
ClickHouse and PostgreSQL twice, deliberately.**

```
ClickHouse A          PostgreSQL           ClickHouse A        ClickHouse B
(raw lake)     -->    (curated +     -->   (correlation  -->   (prices)
                       correlated)          mapping)
```

ClickHouse A is the **raw landing zone** - everything a merchant feed contains,
unfiltered. PostgreSQL holds the **curated catalogue**: only listings that passed
the filter pipeline, plus the canonical core products they correlate to.
Correlation results then travel *back* into ClickHouse A as a mapping table, so
that the price scan can JOIN against it and emit prices only for correlated
products. ClickHouse B holds the resulting price history.

The round trip exists because correlation is relational work over a modest,
curated set - the wrong shape for ClickHouse - while price scanning is a
high-volume columnar scan, the wrong shape for PostgreSQL.

## Diagram

```mermaid
flowchart TB

    subgraph EXT["External"]
        FEEDS["Merchant affiliate feeds"]
        FX["Frankfurter API - FX rates"]
        MERCH["Merchant sites"]
        VISITOR(["Visitor / crawler"])
    end

    subgraph BACKEND["BACKEND BOX"]
        direction TB

        MF["<b>TBS.Services.MerchantFeed</b><br/>fetch + parse, full refeed"]
        LP["<b>TBS.Services.LakeProcessor</b><br/>FilterPipeline + promotion rules"]
        CORR["<b>TBS.Services.Correlation</b><br/>GTIN dedup, barcode + fuzzy"]
        CSYNC["<b>TBS.Services.CorrelationSync</b><br/>consumer + 5-min catch-up"]
        PC["<b>TBS.Services.PriceCollector</b><br/>dual-watermark scan"]
        COREAPI["<b>TBS.Services.CoreApi</b><br/>internal admin API"]

        CHA[("<b>ClickHouse A</b> - raw lake<br/>merchant_products<br/>product_core_mapping")]
        PGCAT[("<b>PostgreSQL thebooksaver</b> - curated<br/>merchant_product_listings<br/>core_products, watermarks")]
        RP{{"<b>Redpanda</b><br/>tbs.correlation-done"}}
    end

    subgraph FRONTEND["FRONTEND BOX"]
        direction TB

        ESYNC["<b>TBS.Services.ElasticSync</b><br/>dual watermark"]
        WEBAPI["<b>TBS.Web.Api</b><br/>BFF"]
        WEB["<b>TBS.Web.Site</b><br/>Next.js, ISR"]
        NGINX["<b>nginx</b>"]

        CHB[("<b>ClickHouse B</b><br/>price_entries<br/>click_events")]
        ES[("<b>Elasticsearch</b><br/>books index")]
        PGUSR[("<b>PostgreSQL thebooksaver_users</b>")]
    end

    subgraph OPS["Operator (WireGuard)"]
        ADMIN["TBS.Admin"]
        MON["TBS.Monitor"]
    end

    FEEDS -->|"fetch + parse"| MF
    PGCAT -.->|"merchants, feed config"| MF
    MF ==>|"raw merchant_products"| CHA

    CHA ==>|"raw rows per merchant"| LP
    PGCAT -.->|"promotion rules"| LP
    LP ==>|"promoted listings"| PGCAT

    PGCAT ==>|"pending listings"| CORR
    CORR ==>|"core_products, decisions"| PGCAT
    CORR -->|"tbs.correlation-done"| RP

    RP -->|"consume"| CSYNC
    PGCAT -.->|"catch-up scan"| CSYNC
    CSYNC ==>|"product_core_mapping"| CHA

    CHA ==>|"JOIN product_core_mapping"| PC
    PGCAT -.->|"2 watermarks"| PC
    PC ==>|"price_entries CROSS-BOX"| CHB

    PGCAT ==>|"core_products CROSS-BOX"| ESYNC
    CHB -->|"cheapest offer"| ESYNC
    ESYNC ==>|"BookDocument"| ES

    VISITOR -->|"HTTPS"| NGINX
    NGINX --> WEB
    WEB -->|"server-side fetch"| WEBAPI
    WEBAPI -->|"search, facets, paging"| ES
    WEBAPI -->|"live prices, offers, clicks"| CHB
    WEBAPI -->|"identity, wishlist, consent"| PGUSR
    WEBAPI -.->|"merchants, 10-min cache"| PGCAT
    WEBAPI -.->|"display-only rates"| FX
    VISITOR -->|"/out 302"| MERCH

    ADMIN --> COREAPI
    MON --> COREAPI
    ADMIN -.->|"direct SQL"| PGCAT
    COREAPI --> PGCAT
    COREAPI --> CHA
    COREAPI -.->|"CROSS-BOX"| CHB
    COREAPI -.->|"CROSS-BOX"| ES

    classDef store fill:#1f3a5f,stroke:#4a90d9,color:#fff
    classDef svc fill:#2d4a3e,stroke:#5cb85c,color:#fff
    classDef ext fill:#4a3a2d,stroke:#d9a441,color:#fff
    class PGCAT,CHA,CHB,ES,PGUSR store
    class MF,LP,CORR,CSYNC,PC,ESYNC,WEBAPI,WEB,NGINX,COREAPI svc
    class FEEDS,FX,MERCH,VISITOR ext
```

Thick arrows are main data flow. Dotted arrows are configuration, watermark or
cached reads.

## Stage by stage

### 1. TBS.Services.MerchantFeed - feeds into the raw lake

Reads active merchants and their feed configuration from PostgreSQL, resolves a
provider through `FeedEngineRegistry`, fetches and parses each feed, and
bulk-inserts parsed products into **ClickHouse A** `merchant_products`.

Up to 4 merchants concurrently (`Worker:MaxConcurrentMerchants`), 300s cycle.
Full refeed each cycle - no incremental watermark. One merchant's failure never
blocks another's, and unparseable rows are logged individually rather than
aborting the batch.

### 2. TBS.Services.LakeProcessor - raw lake into curated catalogue

Reads each active merchant's raw ClickHouse A snapshot (50,000 row limit),
evaluates it against `FilterPipeline` using promotion rules resolved from
PostgreSQL, and promotes passing rows into the **PostgreSQL**
`merchant_product_listings` table.

**This writes to PostgreSQL, not to ClickHouse.** It is the boundary between raw
and curated.

Listings already correlated (`AutoCorrelated` or `ApprovedByOperator`) bypass
filtering entirely, so a later change in sell rank or sub-merchant count can
never drop something already in the core catalogue.

Full rescan per cycle, no watermark - a known limitation noted in the source.

### 3. TBS.Services.Correlation - offers into canonical products

**Entirely PostgreSQL, plus a Redpanda producer. It touches no ClickHouse.**

Batches of 5,000 pending listings: pre-deduplicate by valid GTIN to one
representative per barcode, run enabled algorithms in `execution_order`
(`BarcodeExactAlgorithm`, then `FuzzyMatchAlgorithm`) on representatives only,
propagate each decision to all group members, then execute - AutoCorrelate,
CreateNew, or leave Pending for an operator.

Anything no algorithm could decide falls back to CreateNew.

Results are published to Redpanda `tbs.correlation-done`.

### 4. TBS.Services.CorrelationSync - correlation results back into the lake

Two concurrent paths into **ClickHouse A** `product_core_mapping`
(ReplacingMergeTree, so the newest `mapped_at` wins):

1. **Event-driven** - consumes `tbs.correlation-done`. Handles first-time
   correlations and operator corrections alike.
2. **Catch-up scan** every 5 minutes - reads correlated listings from PostgreSQL
   and upserts them, covering any missed event.

The belt-and-braces design exists because a lost correlation event would
silently prevent a product from ever getting prices.

### 5. TBS.Services.PriceCollector - the only writer of prices

Dual-watermark scan of **ClickHouse A**, writing `price_entries` to **ClickHouse
B**. Both scans JOIN `product_core_mapping`, so only correlated products produce
price entries - zero orphans by design.

- **Ingestion watermark** - products ingested since the last run that are already correlated.
- **Correlation watermark** - products correlated since the last run, which may have been ingested earlier and would otherwise be missed forever.

`core_product_id` is embedded in each row at write time, which is why ClickHouse
B needs no mapping table of its own.

**Nothing else writes prices to ClickHouse B.**

### 6. TBS.Services.ElasticSync - projecting into the search index

Two independent watermark paths into the Elasticsearch `books` index:

1. **Metadata** - `core_products` from PostgreSQL, keyed on `updated_at`, keyset-paginated by id.
2. **Prices** - cheapest offer per product from ClickHouse B, keyed on `price_entries.recorded_at`.

Separate because `core_products.updated_at` does not move when a price changes,
so a single watermark would never notice price movement.

**The indexed price fields are sort and filter metadata only.** Authoritative
prices are read live from ClickHouse B by the product detail page. That is what
makes eventual consistency acceptable here: a briefly stale sort key is
harmless, a briefly stale displayed price is not.

### 7. Serving - TBS.Web.Site and TBS.Web.Api

nginx to Next.js to TBS.Web.Api. Pages are Server Components and ISR-cacheable, so
a server render contains nothing visitor-specific - no region resolution, no
currency conversion (ADR-0006, ADR-0007). Filter, sort and page changes are URL
changes producing a new server render.

TBS.Web.Api reads Elasticsearch for listings and facets, **ClickHouse B live for
authoritative prices and offers**, the user database for identity, wishlists and
consent, and the catalogue database for merchant display data through a
ten-minute in-memory cache. FX rates from Frankfurter are display-only.

#### Where merchant data is merged

**In TBS.Web.Api, at request time. ClickHouse B does not hold merchant identity.**

ClickHouse B `price_entries` carries only what the feed supplied:
`merchant_id`, `external_id`, `seller_name`, `core_product_id`, `price`,
`currency`, `recorded_at`, `merchant_url`. The URL is denormalised deliberately,
so the product page renders offer links from one ClickHouse B read rather than
joining back to ClickHouse A.

Merchant **identity** - display name, logo, `ShipsToCountries`,
`PublishingActive` - lives only in the catalogue PostgreSQL `merchants` table.
`IProductOfferRepository.GetOffersAsync` returns offers keyed by `merchant_id`,
and TBS.Web.Api joins them in memory against `MerchantDirectory`, the ten-minute
`IMemoryCache` over that table. `OutController` does the same.

This is the right way round. `price_entries` is append-only history that must
never be retroactively altered, because an affiliate reconciliation dispute turns
on the price at click time. Stamping merchant names into price rows would freeze
each offer's branding at write time, and `ShipsToCountries` must be current
because region resolution happens client-side (ADR-0006).

**`seller_name` is not the merchant name.** It is the marketplace sub-seller from
the feed. Rendering it as the merchant would be a silent, plausible-looking
error.

**Unused table:** ClickHouse B declares a `merchant_products` table, commented
"present here too so the real-time side can resolve listing metadata without a
cross-cluster read". Nothing writes it - only TBS.Services.PriceCollector writes ClickHouse
B, and it writes `price_entries` only. Either abandoned or an unfinished
migration.

### 8. The revenue path - /out

`/out/{productId}/{merchantId}` resolves the offer from **ClickHouse B**, builds
a destination URL with a generated transaction id, queues the click record for
insertion into ClickHouse B, and issues a **302**.

Every store on this path is on the frontend box. That is why ClickHouse B was
placed there: **a backend box outage stops prices updating, but does not stop the
site earning.**

## Cross-box summary

| # | From | To | Nature |
|---|---|---|---|
| 1 | TBS.Services.PriceCollector (backend) | ClickHouse B (frontend) | Batch `price_entries` inserts - the heaviest link |
| 2 | TBS.Services.ElasticSync (frontend) | catalogue PostgreSQL (backend) | `core_products`, watermarked, batches of 2,000 |
| 3 | TBS.Web.Api (frontend) | catalogue PostgreSQL (backend) | Merchant display data, 10-minute cache |
| 4 | TBS.Services.CoreApi (backend) | ClickHouse B, Elasticsearch (frontend) | Operator-initiated |

No visitor request traverses a cross-box link.

Link 1 carries the pipeline's full price volume and is the one to measure before
provisioning, since it decides whether the vSwitch is adequately sized.

## Confidence

**Verified by reading source:** all eight stages above, from the `Worker`
implementations of TBS.Services.MerchantFeed, TBS.Services.LakeProcessor, TBS.Services.Correlation,
TBS.Services.CorrelationSync, TBS.Services.PriceCollector and TBS.Services.ElasticSync, plus `OutController`,
`MerchantDirectory`, `IClickEventRepository` and `ElasticClientFactory`.

**Not yet verified:** the exact ClickHouse A and B table definitions against
`docker/sql/`, and TBS.Services.CoreApi's controller-level datastore usage.

**Known gap:** `tbs.price-updates`, `tbs.product-updates` and `tbs.feed-ingested`
are declared in `TBS.DataModel/Messaging/Topics.cs` with no producer or consumer
found. Only `tbs.correlation-done` is live. Either vestigial, or an unfinished
event-driven design.

**Known limitations recorded in source:** TBS.Services.MerchantFeed refeeds fully each
cycle; TBS.Services.LakeProcessor rescans fully each cycle with no watermark. Both are
noted as revisit-when-volume-demands.
