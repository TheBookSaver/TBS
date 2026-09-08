-- ClickHouse A (thebooksaver) — raw merchant catalogue and correlation mapping.
--
-- Mounted at /docker-entrypoint-initdb.d, so this runs automatically the first
-- time the container starts against an empty data volume. It is idempotent, so
-- it can also be applied by hand to an existing instance:
--
--   docker exec -i tbs-clickhouse-a clickhouse-client --multiquery < 01-schema.sql
--
-- Previously there was no ClickHouse schema in the repo at all — the DDL lived
-- only as documentation in TBS.DataAccess.ClickHouse/Schema/merchant_products.md
-- with a note to run it manually, which meant a fresh environment came up with
-- no tables and every service failed with UNKNOWN_TABLE.

CREATE DATABASE IF NOT EXISTS thebooksaver;

-- ─────────────────────────────────────────────────────────────────────────────
-- merchant_products — one row per merchant listing, as ingested from the feed.
-- Column set mirrors TBS.DataModel.Models.Product.MerchantProduct.
-- ─────────────────────────────────────────────────────────────────────────────
CREATE TABLE IF NOT EXISTS thebooksaver.merchant_products
(
    merchant_id             Int32,
    external_id             String,
    -- Deterministic surrogate id derived from the natural key, since ClickHouse
    -- has no identity type. MATERIALIZED columns are computed on insert and
    -- must not be supplied by the application.
    id                      UInt64 MATERIALIZED cityHash64(merchant_id, external_id),
    title                   String,
    description             Nullable(String),
    link                    Nullable(String),
    image_link              Nullable(String),
    availability            Nullable(String),
    price                   Decimal(12, 2),
    -- GBP, not TRY: the launch markets are Ireland and the UK. A row arriving
    -- without a currency would otherwise be labelled Turkish Lira, which
    -- renders as a believable but wrong price.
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
    seller_name             Nullable(String),
    sell_rank               Int32 DEFAULT 0,
    sub_merchant_count      Int32 DEFAULT 0,
    ingested_at             DateTime64(3) DEFAULT now64(3)
)
ENGINE = ReplacingMergeTree(ingested_at)
ORDER BY (merchant_id, external_id);

-- ─────────────────────────────────────────────────────────────────────────────
-- product_core_mapping — links a merchant listing to a curated CoreProduct.
-- Written by TBS.Services.Correlation; read when stamping core_product_id onto prices.
-- ─────────────────────────────────────────────────────────────────────────────
CREATE TABLE IF NOT EXISTS thebooksaver.product_core_mapping
(
    merchant_id     Int32,
    external_id     String,
    core_product_id Int64,
    mapped_at       DateTime64(3) DEFAULT now64(3)
)
-- Replacing on mapped_at so a re-correlation supersedes the previous mapping
-- rather than leaving a listing pointing at two different products.
ENGINE = ReplacingMergeTree(mapped_at)
ORDER BY (merchant_id, external_id);
