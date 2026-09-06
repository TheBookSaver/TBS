# `merchant_products` ClickHouse table (reference DDL)

> **Note:** This is documentation only, not an executable `.sql` project file. It was previously
> `Schema/merchant_products.sql`, but Visual Studio's T-SQL language service tried to validate it
> as SQL Server syntax and flagged every ClickHouse-specific construct (`MATERIALIZED`,
> `Nullable(...)`, `LowCardinality`, `ENGINE = ReplacingMergeTree(...)`, `cityHash64`, `now64`,
> `CREATE TABLE IF NOT EXISTS`) as an error. Kept as Markdown instead to avoid that false-positive
> noise while still preserving syntax highlighting.

There is currently no automated ClickHouse migration tool in this repo (`TBS.DataAccess.ClickHouse`
only has a bare `ClickHouseConnectionFactory`), so this script should be run manually (e.g. via
`clickhouse-client`) against both ClickHouseA (`thebooksaver`) and ClickHouseB (`thebooksaver_rt`) as
needed, until a proper migration mechanism is introduced.

Column set mirrors `TBS.DataModel.Models.Product.MerchantProduct` and is derived from the Google
Merchant Center product feed specification. Author/Publisher/Translator/Editor are intentionally
**not** flat columns here â€” Google's schema has no dedicated fields for them, so they are
preserved raw in `product_detail_json` and extracted later by the correlation/enrichment pipeline
into the core `products` + `product_contributors` + `contributor_roles` tables.

```sql
CREATE TABLE IF NOT EXISTS merchant_products
(
    merchant_id             Int32,
    external_id             String,
    -- Deterministic surrogate id derived from the natural key, since ClickHouse has no
    -- identity/sequence type. MATERIALIZED columns are computed automatically on insert and
    -- must not (cannot) be supplied by the application.
    id                      UInt64 MATERIALIZED cityHash64(merchant_id, external_id),
    title                   String,
    description             Nullable(String),
    link                    Nullable(String),
    image_link              Nullable(String),
    availability            Nullable(String),
    price                   Decimal(12, 2),
    currency                LowCardinality(String) DEFAULT 'GBP',
    sale_price              Nullable(Decimal(12, 2)),
    gtin                    Nullable(String),
    mpn                     Nullable(String),
    brand                   Nullable(String),
    condition               Nullable(String),
    is_adult                Nullable(UInt8),
    google_product_category Nullable(String),
    product_type            Nullable(String),
    item_group_id           Nullable(String),
    product_detail_json     Nullable(String),
    sell_rank               Int32 DEFAULT 0,
    sub_merchant_count      Int32 DEFAULT 0,
    ingested_at             DateTime64(3) DEFAULT now64(3)
)
ENGINE = ReplacingMergeTree(ingested_at)
ORDER BY (merchant_id, external_id);
```
