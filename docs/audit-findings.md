# The Book Saver — Pre-Rebuild Audit Findings

Source-level audit of the legacy `BookHawk` solution (22 projects), performed before the
strangler rebuild into the `TBS` solution. All line references point at the **legacy** tree
under `BookHawkDev/BookHawk/` as it stood at audit time.

Each item records how it was verified. Findings marked **Verified directly** were confirmed
by reading the source; findings marked **Reported, not reproduced** are carried forward for
confirmation when the relevant project is ported.

---

## 1. System overview

The pipeline, established during the audit:

```
merchant feeds
  -> BHMerchantFeed        (fetch + parse)          -> ClickHouse A  merchant_products
  -> BHLakeProcessor       (FilterPipeline)         -> PostgreSQL    merchant_product_listings
  -> BHCorrelation         (algorithms + Redpanda)  -> PostgreSQL    core_products
  -> BHCorrelationSync     (Kafka + catch-up scan)  -> ClickHouse A  product_core_mapping
  -> BHPriceCollector      (dual watermark, JOINs mapping) -> ClickHouse B  price_entries
  -> BHElasticSync         (dual watermark)         -> Elasticsearch books index
```

`BHCoreApi` serves internal clients (`BHCoreAdmin`, `BHMonitor`). `BHWeb.*` serves the public
site. Prices displayed on the product detail page are read live from ClickHouse B; the price
fields in Elasticsearch are sort/filter metadata only, which is what makes the eventual
consistency there acceptable.

Project dependency graph is a clean 5-tier DAG with no cycles.

---

## 2. Confirmed defects

### 2.1 PriceCollector correlation watermark advances on the wrong column
**Severity: High — non-convergence and duplicate writes**
**Verified directly.**

- `src/Services/BHPriceCollector/Worker.cs:93`
- `src/Libraries/BHDataAccess.ClickHouse/MerchantProductRepository.cs:156-176`

The correlation scan query filters and orders on `pcm.mapped_at`:

```sql
WHERE  pcm.mapped_at > '{ts}'
ORDER  BY pcm.mapped_at ASC
LIMIT  {limit}
```

but the worker advances that watermark using `newlyCorrelated.Max(p => p.IngestedAt)`.

The in-code comment reasons that `IngestedAt <= mapped_at` so nothing is skipped. That is true
for *skipping*, but it means the watermark is set **below** the range actually processed. For a
product ingested weeks ago and correlated today, the watermark regresses to the old ingest
timestamp and the next cycle re-selects everything correlated since then. The scan can
re-insert the same price entries indefinitely rather than converging.

**Fix:** return `mapped_at` from the query and advance on it, via the shared keyset
`WatermarkProcessor`.

---

### 2.2 PriceCollector loses rows on the boundary timestamp
**Severity: High — permanent silent data loss**
**Verified directly.**

- `src/Libraries/BHDataAccess.ClickHouse/MerchantProductRepository.cs:134-154`
- `src/Services/BHPriceCollector/Worker.cs:73`

```sql
WHERE  mp.ingested_at > '{ts}'
ORDER  BY mp.ingested_at ASC
LIMIT  {limit}
```

with the watermark then set to the maximum returned `ingested_at`. There is no id tiebreaker.
If more rows share the boundary timestamp than fit inside `LIMIT`, the next cycle's strict `>`
excludes them permanently.

This is the exact failure that `BHCorrelationSync` defends against with a 5-second overlap and
that `BHElasticSync` solves properly with a keyset cursor.

**Fix:** keyset pagination (timestamp + id tiebreaker, id reset on timestamp advance).

---

### 2.3 CorrelationSync silently drops messages it failed to handle
**Severity: High — silent message loss, masked by the catch-up scan**
**Verified directly.**

- `src/Services/BHCorrelationSync/Worker.cs:115-125`

```csharp
catch (Exception ex)
{
	logger.LogError(ex,
		"Failed to handle CorrelationDoneMessage (key={Key}); offset not committed.",
		result.Message.Key);
}
```

The loop then continues to the next message. Kafka offsets are **cumulative**: the next
successful `consumer.Commit(result)` commits a higher offset and implicitly commits the failed
one. The message is dropped, directly contradicting the log line.

This has not surfaced in practice because the 5-minute catch-up scan
(`Worker.cs:187-221`) eventually re-syncs the same mapping from PostgreSQL.

**Fix:** a dead-letter topic or a bounded blocking retry before advancing. Requires a
deliberate delivery-semantics decision at port time.

---

### 2.4 Silent truncation in two places
**Severity: High — silent data loss**
**Verified directly (LakeProcessor cap); reported for feed providers.**

- `src/Services/BHLakeProcessor/Worker.cs:30` — `ClickHouseFetchLimit = 50_000`, applied per
  merchant with no pagination loop and no warning when the limit is reached. A merchant with
  more than 50,000 products has the remainder silently ignored every cycle.
- `src/Libraries/BHFeedEngine` providers (`GenericCsvProvider`, `AmazonProvider`,
  `GoogleShoppingProvider`) — `yield break` on reaching `feed.MaxPages` with no signal that the
  feed was incomplete.

**Fix:** real pagination in both, per the user's decision. A hard safety ceiling may remain but
must log and emit a metric if ever hit.

---

### 2.5 Promotion is chunked but not transactional
**Severity: Medium — partial state on failure**
**Verified directly. Fixed during the port.**

- `src/Libraries/BHDataAccess.PostgreSQL/MerchantProductListingRepository.cs`

`PromoteBatchAsync` issues `INSERT ... ON CONFLICT` in chunks of 500 with each chunk
auto-committing. A failure mid-batch leaves earlier chunks committed and later ones not.

Notably `GetCoreProductIdsAsync` in the *same file* does use an explicit transaction with an
`ON COMMIT DROP` temp table. The safety guarantees are asymmetric within one class.

**Fix applied:** the whole batch now runs in a single transaction. Chunking is retained,
because it bounds statement size and parameter count, which is a protocol concern rather than
a durability one; the chunks simply commit together now.

---

### 2.7 Cancellation tokens are accepted but not passed to Dapper
**Severity: Medium — cancellation has no effect during query execution**
**Verified directly. NOT yet fixed.**

- `src/Libraries/TBS.DataAccess.PostgreSQL/*.cs` — 28 of 29 Dapper call sites

This finding **corrects section 7 of this document**, which recorded the PostgreSQL layer as
having "async/await with `CancellationToken` on every method". That is true of the method
*signatures* and of the `conn.OpenAsync(ct)` call, but the Dapper calls themselves drop the
token:

```csharp
await conn.ExecuteAsync(sql, new { Id = id });          // ct not passed
await conn.QueryAsync<T>(sql, new { ... });             // ct not passed
```

Dapper only observes cancellation when given a `CommandDefinition` carrying the token. As
written, a cancellation requested *after* a query starts is ignored until the query completes,
so a shutting-down worker blocks on any long-running statement rather than stopping promptly.

Only `MerchantProductListingRepository.GetCoreProductIdsAsync` was already correct.

**Status:** `PromoteBatchAsync` was fixed alongside the 2.5 transaction change. The remaining
27 sites are a mechanical but non-uniform change (single-line and multi-line call shapes), and
are deliberately deferred to a dedicated step rather than attempted as a scripted rewrite.

The lesson recorded from the port scripts applies here: a bulk regex transform over varied C#
call shapes is exactly the kind of change that appears to work and silently corrupts.

---

### 2.6 Open redirect in the affiliate click-out endpoint
**Severity: Medium — requires a malicious or compromised merchant feed**
**Verified directly.**

- `src/BHWeb/BHWeb.Api/Controllers/OutController.cs:63-78`

`Redirect(destination)` is called with no validation that `destination` is an absolute
`http`/`https` URL. The value derives from `offer.Value.MerchantUrl`, which originates in
merchant feed data (the `link` field), not from anonymous request input.

Scoped as Medium rather than Critical for that reason: exploiting it requires control of a
merchant feed. A protocol-relative (`//attacker.example`) or `javascript:` value would still
reach the `Location` header.

**Fix:** `Uri.TryCreate(..., UriKind.Absolute, out var uri)` and assert
`uri.Scheme is "http" or "https"` before redirecting.

---

## 3. Security and hygiene items

### 3.1 Timing-unsafe API key comparison
**Verified directly.** `src/Services/BHCoreApi/Middleware/ApiKeyMiddleware.cs:23` uses `!=`,
which short-circuits on first differing byte. The file's own comment names JWT bearer auth as
the intended upgrade path.
**Fix:** `CryptographicOperations.FixedTimeEquals` over UTF-8 bytes, or move to JWT.

### 3.2 Hardcoded fallback connection string in source
**Verified directly.** `src/BHWeb/BHWeb.Identity/BhIdentityDbContextFactory.cs:18` embeds
`Host=localhost;...;Username=postgres;Password=postgres` as a design-time fallback.
**Fix:** require configuration; fail fast if absent.

### 3.3 Credentials in `appsettings.json`
**Verified directly. Fixed during the port.** Every committed credential was a `changeme`
placeholder, and `docker/docker-compose.prod.yml` already used `${VAR}` injection correctly, so
this was **not** a leaked-secret incident. The defect is structural: password-bearing connection
strings living in `appsettings.json` at all is how a real secret eventually gets committed.

**Fix applied:** no `appsettings.json` in the new tree contains a credential. They hold
non-secret defaults only: poll intervals, batch sizes, and service addresses that are identical
for every developer. Connection strings and keys come from environment variables in containers
and from user secrets in development; all thirteen projects that consume a secret have a
`UserSecretsId`. `.env.example` documents the variable names without carrying values, and
`.env` is gitignored. See `configuration.md`.

Note this was largely fixed by construction rather than by editing: the ported services were
given fresh minimal `appsettings.json` files rather than copies of the legacy ones.

### 3.4 Unenforced algorithm contract
**Verified directly.** `src/Services/BHCorrelation/Worker.cs:103` uses
`unresolved.Zip(algDecisions)`, which assumes one decision per input in input order.

Both current implementations honour this — `BarcodeExactAlgorithm` appends sequentially and
`FuzzyMatchAlgorithm` writes to a pre-sized array by index — so there is **no live bug**. But
`ICorrelationAlgorithm` neither documents nor enforces the contract, so a third implementation
could silently misalign decisions onto the wrong listings.
**Fix:** document the contract on the interface and assert count/order at the call site.

---

## 4. Structural duplication

Roughly 1,500 lines of the service layer are copy-paste. This is why the rebuild introduces a
foundation tier *before* porting any service.

| Duplication | Location | Replacement |
|---|---|---|
| ~175 lines/service of identical `Program.cs` setup (Npgsql switch, OpenTelemetry + Prometheus, health checks) across all 7 services | `src/Services/*/Program.cs` | `TBS.ServiceDefaults` |
| Identical `try/catch(OperationCanceledException)/catch(Exception)/Task.Delay` loop in 6 workers | `src/Services/*/Worker.cs` | `PollingWorkerBase` |
| Three independent watermark/keyset implementations | `BHElasticSync`, `BHCorrelationSync`, `BHPriceCollector` | `WatermarkProcessor` |
| Identical multi-stage Dockerfiles | `src/Services/*/Dockerfile` | shared base template |

The three watermark implementations are at three different correctness levels:

- **`BHElasticSync/Worker.cs:84-93`** — correct. Timestamp + `afterId` tiebreaker, id reset on
  timestamp advance, persisted per batch. **This is the reference implementation** the shared
  `WatermarkProcessor` is generalized from.
- **`BHCorrelationSync/Worker.cs:211-214`** — crude but safe. `Max(CorrelatedAt).AddSeconds(-5)`
  deliberately re-processes a window, relying on idempotent insert.
- **`BHPriceCollector/Worker.cs:64-103`** — defective. See 2.1 and 2.2.

Other cross-cutting gaps: no options pattern (raw `IConfiguration.GetValue` with scattered
defaults, no startup validation); health checks registered but with no dependency probes, so
`/health` returns 200 even when a store is unreachable; no Polly anywhere; four pure workers
carry a full `WebApplication` host solely to expose `/health` and `/metrics`.

---

## 5. Verified correct — do not "fix" during the port

These were flagged by automated analysis and **disproved** by reading the source. They are
recorded here so the same false positives are not re-raised later.

### 5.1 `HttpClientExtensions` disposal is correct
`src/Common/BHCommon.Http/HttpClientExtensions.cs:12-14` was reported as disposing the response
before the content was read. It does not. `using var response` disposes at end of method scope,
and `return await response.Content.ReadAsStringAsync(cts.Token)` completes the read before the
method returns. **No change required.**

### 5.2 GTIN group `CreateNew` propagation does not duplicate CoreProducts
`src/Services/BHCorrelation/Worker.cs:117-125` propagates a representative's decision to all
group members, and each member then executes `CreateNew` independently at `Worker.cs:158`. This
looks like it would create one CoreProduct per member.

It does not, because:
- `src/Tools/BHMigrator/Migrations/M0019_UniqueBarcode.cs:19-22` creates a **partial** unique
  index: `ON core_products (barcode) WHERE barcode <> ''`.
- `src/Libraries/BHDataAccess.PostgreSQL/CoreProductRepository.cs:67-95` uses
  `ON CONFLICT DO NOTHING ... RETURNING id` and falls back to selecting the existing row's id
  when the insert is skipped.

Members of a valid-GTIN group therefore converge on one CoreProduct. Barcode-less listings
(`barcode = ''`) are excluded from the index and intentionally each get their own row.
**The design is sound.**

Minor note: the `ON CONFLICT DO NOTHING` has no conflict target, so it absorbs *any* constraint
violation while the fallback lookup assumes a barcode conflict. Worth tightening to
`ON CONFLICT (barcode)` during the port, but it is not a live defect.

---

## 6. Confidence and remaining gaps

**High confidence:** dependency graph, project inventory, end-to-end data flow, watermark
semantics, correlation pipeline, data access patterns, authentication/authorization model.

**Moderate confidence, to be read when the relevant project is ported (all Tier 4):**
- `BHMonitor` internals
- The ~26 FluentMigrator migrations individually (only `M0007`, `M0008`, `M0019`, `M0026` read)
- Avalonia / WinForms UI layers

None of these affect the port ordering.

---

## 7. Notes on things that are already good

Worth stating explicitly so they survive the rebuild:

- The PostgreSQL data access layer is consistently correct — Dapper with parameterized queries
  throughout, `async`/`await` with `CancellationToken` on every method, `await using` disposal.
- Models are centralized in `BHDataModel` with no duplication across the three stores.
- `BHWeb` layering (`Contracts` -> `DataAccess` / `Identity` -> `Api` -> `Migrations`) is clean.
- Identity enforces 2FA on both `merchant-panel` and `staff` policies, and stores per-merchant
  permissions in a table rather than as role claims to avoid session bloat — a deliberate and
  correct call.
- Central Package Management and `TreatWarningsAsErrors` were already enabled.
- The click-out endpoint's use of 302 over 301, and its separation of the click record (recorded
  regardless of consent) from the analytics session id (consent-gated), reflect careful
  PECR/GDPR reasoning that should be preserved verbatim.
