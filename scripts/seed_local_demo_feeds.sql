-- Seeds three demo merchants and their feeds for the local walkthrough.
--
-- Three rather than one on purpose: a price-comparison site is only meaningfully
-- exercised when the same book carries competing offers. All three feeds list
-- the same ISBNs, so correlation collapses them onto one core product and the
-- product page has something to compare.
--
-- Run AFTER the migrator, which creates the tables and seeds the built-in feed
-- schemas (M0004, corrected by M0006 and M0021).
--
--   Get-Content scripts/seed_local_demo_feed.sql -Raw |
--     docker compose -f docker-compose.yml exec -T postgres psql -U TBSUser01 -d thebooksaver
--
-- Idempotent: safe to re-run. See docs/end-to-end-walkthrough.md.

BEGIN;

-- ── Merchants ───────────────────────────────────────────────────────────────
INSERT INTO merchants (name, website_url, countries, scraping_active, publishing_active)
SELECT v.name, v.url, ARRAY['GB'], true, true
FROM (VALUES
	('Fixture Books', 'http://feed-fixture'),
	('Second Shelf',  'http://feed-fixture'),
	('Book Depot',    'http://feed-fixture')
) AS v(name, url)
WHERE NOT EXISTS (SELECT 1 FROM merchants m WHERE m.name = v.name);

-- ── Feeds ───────────────────────────────────────────────────────────────────
-- provider_type must match GoogleShoppingProvider.ProviderType exactly: that is
-- how FeedEngineRegistry resolves the provider. A typo is not a startup error —
-- the registry simply fails to resolve and the merchant is skipped silently.
--
-- schema_id is looked up by name rather than hardcoded, because identity values
-- depend on migration order.
--
-- paging_param_name stays NULL: each fixture is a single document, and a paged
-- configuration would make PagedFeedReader request a page that does not exist.
INSERT INTO merchant_feeds (
	merchant_id, name, base_url, original_url, format, provider_type,
	schema_id, is_active, page_delay_ms, error_cooldown_ms, max_retries, max_pages
)
SELECT
	m.id,
	v.name || ' Google Shopping feed',
	'http://feed-fixture/' || v.slug || '.xml',
	'http://feed-fixture/' || v.slug || '.xml',
	'XML',
	'GoogleShopping',
	s.id,
	true, 0, 2000, 3, 1
FROM (VALUES
	('Fixture Books', 'fixture-books'),
	('Second Shelf',  'second-shelf'),
	('Book Depot',    'book-depot')
) AS v(name, slug)
JOIN merchants m ON m.name = v.name
CROSS JOIN feed_schemas s
WHERE s.name = 'Google Shopping XML (RSS 2.0 + g: namespace)'
  AND NOT EXISTS (
	  SELECT 1 FROM merchant_feeds f
	  WHERE f.merchant_id = m.id
		AND f.base_url = 'http://feed-fixture/' || v.slug || '.xml'
  );

COMMIT;

-- ── Verification ────────────────────────────────────────────────────────────
-- No rows here means nothing will ever be ingested, and every downstream stage
-- will look broken for the wrong reason.
SELECT m.name AS merchant, f.provider_type, f.base_url, f.is_active, s.name AS schema
FROM merchant_feeds f
JOIN merchants m ON m.id = f.merchant_id
LEFT JOIN feed_schemas s ON s.id = f.schema_id
ORDER BY m.name;
