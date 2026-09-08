-- ClickHouse B (thebooksaver_rt) — real-time price and click data.
--
-- Mounted at /docker-entrypoint-initdb.d, so this runs automatically the first
-- time the container starts against an empty data volume. It is idempotent, so
-- it can also be applied by hand to an existing instance:
--
--   docker exec -i tbs-clickhouse-b clickhouse-client --multiquery < 01-schema.sql

CREATE DATABASE IF NOT EXISTS thebooksaver_rt;

-- ─────────────────────────────────────────────────────────────────────────────
-- price_entries — a price snapshot per merchant listing over time.
--
-- Column set and types mirror TBS.DataModel.Models.PriceEntry. core_product_id is
-- stamped at write time from product_core_mapping; rows with 0 are uncorrelated
-- and are excluded by TBS.Services.ElasticSync.
--
-- Append-only history, never updated: the price at click time is what an
-- affiliate reconciliation dispute turns on, so a snapshot must not be
-- retroactively altered.
-- ─────────────────────────────────────────────────────────────────────────────
CREATE TABLE IF NOT EXISTS thebooksaver_rt.price_entries
(
    merchant_id     Int32,
    external_id     String,
    seller_name     Nullable(String),
    core_product_id Int64,
    price           Decimal(12, 2),
    currency        LowCardinality(String) DEFAULT 'GBP',
    recorded_at     DateTime64(3) DEFAULT now64(3),
    -- Destination URL from the feed, denormalised so the product page renders
    -- offer links from one ClickHouse B read instead of joining back to A.
    merchant_url    Nullable(String)
)
ENGINE = MergeTree
-- Ordered by (core_product_id, merchant_id, recorded_at) because every read is
-- "latest price for this product", which becomes a primary-key range scan.
ORDER BY (core_product_id, merchant_id, recorded_at);

-- ─────────────────────────────────────────────────────────────────────────────
-- click_events — analytics copy of outbound affiliate clicks.
--
-- Deliberately duplicates web.affiliate_clicks in PostgreSQL. ClickHouse
-- accepts inserts at-least-once and enforces no uniqueness, so duplicates are
-- possible: fine for trend reporting, unacceptable for arguing about a payout.
-- The PostgreSQL row is the financial source of truth; this is the analytics
-- copy.
--
-- ip_hash is HMAC(secret, ip + weekly salt epoch), never a raw address.
--
-- Retention: 24 months. click_events holds pseudonymous personal data
-- (ip_hash, session_id, user_agent), so an unbounded log is both a storage and a
-- data-protection problem. 24 months comfortably outlives any affiliate
-- reconciliation window while keeping the retention period defensible.
-- ─────────────────────────────────────────────────────────────────────────────
CREATE TABLE IF NOT EXISTS thebooksaver_rt.click_events
(
    click_id        String,
    -- Int64, matching price_entries and ClickHouse A product_core_mapping, and
    -- the long on the C# models. Unsigned here would mean every read that joins
    -- or compares against those tables needs a cast, and a negative id would
    -- arrive as a plausible enormous positive rather than an error.
    core_product_id Int64,
    merchant_id     Int32,
    external_id     String,
    price_shown     Decimal(12, 2),
    currency        LowCardinality(String) DEFAULT 'GBP',
    clicked_at      DateTime64(3) DEFAULT now64(3),
    session_id      String DEFAULT '',
    user_agent      String DEFAULT '',
    referrer        String DEFAULT '',
    ip_hash         String DEFAULT ''
)
ENGINE = MergeTree
-- Monthly partitions: every read of this table is bounded by a period, so
-- partition pruning does the time filtering. That is also what makes the TTL
-- cheap, since expiry drops whole parts rather than rewriting them.
PARTITION BY toYYYYMM(clicked_at)
-- merchant_id leads because the queries that matter commercially are
-- reconciliation and dispute ("this merchant, this period"): an affiliate
-- network's conversion report is per merchant, and being unable to answer it is
-- lost revenue. Product-level questions ("which offers convert") are
-- optimisation, so they get the second key rather than the first. The period
-- half of that query is already served by the partition, so clicked_at does not
-- need to lead here.
--
-- Reconciling a specific click_id is a scan within one month's partition, which
-- is acceptable in ClickHouse. Add a bloom filter index on click_id only if that
-- proves otherwise in practice.
ORDER BY (merchant_id, clicked_at, core_product_id)
TTL toDateTime(clicked_at) + INTERVAL 24 MONTH;


