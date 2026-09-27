# Deploying TBS.Services.Images

This service and its nginx origin are now in `docker-compose.backend.yml`, as `images` and
`covers-nginx`. Storage is provisioned by `deploy/provision-cover-storage.sh` (ADR-0029).
This file records the configuration they need and why each piece is shaped the way it is.

## Required configuration

| Setting | Environment variable | Notes |
|---|---|---|
| Catalogue database | `ConnectionStrings__PostgreSQL` | The `thebooksaver` database on the backend box. Supplied the same way the other services get theirs. |
| Storage root | `Images__StorageRoot` | Defaults to `/var/lib/tbs/covers`. Must be a host bind mount, per ADR-0016's rule for stateful services. |
| Politeness delay | `Images__DefaultMerchantRequestDelay` | Defaults to 250 ms between consecutive requests to the same merchant. |
| Per-merchant delay | `Images__MerchantRequestDelays__{merchantId}` | Overrides the default. ADR-0028 warns backfill duration is set by the largest merchant, not by total throughput, so this is the number that matters most for a large marketplace. |
| Batch size | `Worker__BatchSize` | Products per cycle. |
| Poll interval | `Worker__PollIntervalSeconds` | |

There is no `ConnectionStrings` section in `appsettings.json`, matching the other services -
connection strings arrive from the environment, never from a checked-in file.

## Storage volume

The bind mount holds two trees:

```
{StorageRoot}/originals/{s1}/{s2}/{id:x8}
{StorageRoot}/variants/{s1}/{s2}/{id:x8}-{d|c|t}.{avif|webp|jpg}
```

Sizing is settled by **ADR-0029**. ADR-0028 commits to ~10 TB based on an assumed 80 KB
average original; the first real measurement was **289 KB**, which puts the true projection
nearer **~23.8 TB** (~19.8 TB originals, ~4.0 TB variants at 70M covers). The array is
provisioned at **48 TB** against that — roughly 50% utilisation, which leaves room both for
that measurement being unrepresentative (n=12, one merchant) and for enabling WebP and AVIF,
neither of which is in the projection because `Worker` currently always requests
`CoverTier.LongTail`.

Provision with `deploy/provision-cover-storage.sh` from the repository root. It creates the
array, formats it, and mounts it — see the filesystem notes below for why each flag matters.

Filesystem: **XFS**, created stripe-aligned. ext4 fixes its inode count at mkfs time, and this
workload reaches ~280M files at full catalogue size - sizing that wrong means either
exhausting inodes with terabytes free, or wasting hundreds of gigabytes on an oversized inode
table. XFS allocates inodes dynamically. Mount with `noatime`, or every image read triggers a
metadata write. `inode64` must be in effect: under `inode32`, inode allocation is confined to
the first terabyte of a 48 TB volume and fails with the array almost empty.

### There is no redundancy

ADR-0029 chose **RAID 0**, so **any single disk failure loses all 48 TB**. This is deliberate:
covers are re-acquirable derived data, and `covers.nginx.conf` falls through to
`/placeholder/{thumb,card,detail}.jpg`, so an array loss renders placeholders rather than
errors. Do not store anything here that is not re-acquirable.

Recovery is not a rebuild — RAID 0 has none. It is:

1. Replace the disk and re-run `deploy/provision-cover-storage.sh`.
2. **Invalidate every row in `core_product_covers`** — the whole table, not a range. Skipping
   this is the trap: the worker would otherwise believe every cover already exists, never
   re-harvest, and the site would serve placeholders indefinitely with nothing alerting anyone.
3. Let the service re-acquire, and expect **months**. Backfill is rate-limited per merchant,
   so one marketplace holding 30M covers is ~87 days on its own regardless of parallelism.


## Serving

`covers.nginx.conf` in this folder serves the stored variants. It is kept here rather than in
the deployment repository because its URL-to-path mapping is derived from
`FileSystemCoverStore` and `CoverVariant` in this project; separated, the two would drift
apart silently and the failure mode is every cover 404ing at once.

It needs:

- read access to the same bind mount, at the `root` path in the config
- placeholder images at `{root}/placeholder/{thumb,card,detail}.jpg`, which is what lets the
  API emit a cover URL for every product without knowing whether one was acquired
- stock nginx. No OpenResty and no Lua module: the URL carries the id in the same hex
  encoding the paths use, so every component is a plain regex capture.

## Order of operations

1. Apply migrations up to at least M0028 (`core_product_cover_candidates`, `core_product_covers`).
2. Set `merchants.cover_rehosting_permitted` for merchants whose agreement allows re-hosting.
   It defaults to **false**, so a freshly migrated database acquires nothing at all - that is
   deliberate, not a fault.
3. Start this service. It harvests candidates from `merchant_products` and acquires covers.
4. Point nginx at the volume.

## Known gaps

- The nginx config has never been run. The C# side asserts the URL shape and the on-disk
  naming independently, but nothing tests the config that joins them.
- `Worker` always requests `CoverTier.LongTail`, so AVIF and WebP are implemented but never
  generated. Hot-set membership has no table yet.
- Backfill is ordered by core product id, not by demand as ADR-0028 asks, because no
  popularity signal exists yet.
