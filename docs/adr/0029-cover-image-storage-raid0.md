# ADR-0029: Cover image storage is a single RAID 0 array

- **Status:** Proposed
- **Date:** 2026-09-06

## Context

ADR-0028 committed to self-hosting cover images and left provisioning open. It
records a day-one storage commitment of roughly 10 TB, then immediately marks
that figure as under review: the first real acquisition run measured ~289 KB per
original against the assumed 80 KB, which puts the true projection nearer
**~23.8 TB** (~19.8 TB originals, ~4.0 TB variants) at 70M covers.

The box available until launch has four 16 TB enterprise HDDs. Each is
partitioned 12 TB for images and 4 TB for everything else, so the image storage
question is what to do with four 12 TB partitions totalling 48 TB raw.

The layout contract is already fixed by code. `FileSystemCoverStore` writes
`{root}/originals/{s1}/{s2}/{id:x8}` and
`{root}/variants/{s1}/{s2}/{id:x8}-{t|c|d}.{ext}`, where `s1` and `s2` are the
low-order hex bytes of the core product id. `covers.nginx.conf` resolves the same
paths from a single `root`. `ICoverStore` is given exactly one
`Images__StorageRoot` and has no concept of a device. Any layout that requires
the application to choose between disks is therefore a code change to a contract
that two files already warn must not drift.

Scale matters for the filesystem choice more than for the array choice: ~280M
files at full catalogue size.

## Decision

**The four 12 TB partitions are combined into a single RAID 0 array, formatted
XFS, mounted `noatime`, and exposed as one `Images__StorageRoot`.**

- `mdadm` RAID 0, striped across all four partitions. 48 TB usable.
- XFS, created stripe-aware so allocation aligns to the array geometry.
- `inode64` in effect, so inode allocation is not confined to the first terabyte
  of a 48 TB volume.
- `noatime`, so serving an image does not trigger a metadata write.
- One mount point, one bind mount into the Images and nginx containers.

### Alternatives rejected

| Option | Usable | One disk fails | Why not |
|---|---:|---|---|
| **RAID 0** (chosen) | 48 TB | lose everything | Accepted, see below |
| JBOD + symlink farm | 48 TB | lose ~25% | Needs 512 symlinks mapping 256 `s1` buckets to four disks, and the absolute symlink targets dangle inside containers unless every disk is separately mounted at matching paths. Materially more to build, operate and recover. |
| RAID 10 | 24 TB | survives one | ~99% full on day one against the ~23.8 TB projection. No headroom for the n=12 measurement being wrong, and none for WebP or AVIF. |
| RAID 6 | 24 TB | survives any two | Same capacity ceiling as RAID 10, with worse write behaviour for ~280M small files. |
| RAID 5 | 36 TB | survives one | Headroom and redundancy, but rebuild across 12 TB members is long and is itself the window in which a second failure is most likely. |
| LVM linear concat | 48 TB | lose everything | Same total-loss exposure as RAID 0 with none of the striping benefit. Strictly dominated. |

## Consequences

### Positive

- **One mount point.** The existing single-root contract in
  `FileSystemCoverStore` and `covers.nginx.conf` is satisfied with no code
  change, no per-disk mapping, and no symlink farm to build, verify or repair.
- **Headroom.** 48 TB against a ~23.8 TB projection is roughly 50% utilisation,
  which leaves room both for ADR-0028's n=12 sample being unrepresentative and
  for enabling WebP and AVIF later. `Worker` currently always requests
  `CoverTier.LongTail`, so neither format is generated yet and neither is in the
  projection.
- Striping distributes I/O across four spindles, which helps the encode-heavy
  backfill pass more than it helps steady-state serving.

### Negative / accepted costs

- **Any single disk failure destroys the entire 48 TB array.** This is the whole
  cost of the decision and it is accepted knowingly. With four members, the
  array's annualised failure probability is roughly **four times** that of a
  single disk, and the outcome is total rather than partial. JBOD would have lost
  ~25% for the same event.
- **Recovery is measured in months, not days.** Covers are re-acquirable derived
  data, so nothing is permanently lost, but ADR-0028 is explicit that backfill is
  rate-limited **per merchant** rather than by aggregate throughput: a single
  marketplace holding 30M covers is ~87 days on its own. A full re-acquisition of
  ~70M covers is a launch-schedule event.
- **Recovery has a database step that is easy to miss.** `core_product_covers`
  will still assert that every cover exists. After an array loss those rows must
  be invalidated wholesale — not for a shard range, as JBOD would have required,
  but for the entire table — or the worker will never re-harvest and the site
  serves placeholders indefinitely.
- **Visitor impact is degradation, not failure.** `covers.nginx.conf` already
  falls through to `/placeholder/$cover_variant.jpg`, so a lost array renders
  placeholders rather than 404s. This is the property that makes the risk
  tolerable; it is not a substitute for redundancy.
- There is still no backup. Disk redundancy was the only protection against loss
  and this decision removes it, so the storage tier is now explicitly
  loss-tolerant by design rather than protected.

### Notes

RAID 0's throughput advantage is not the justification. The serving workload is
~4M image requests per month against ~280M small files — roughly 1.5 requests per
second, where striping is close to irrelevant. The justification is that it
satisfies the single-root contract directly and removes an entire class of
provisioning and container-mount complexity. The throughput gain is real only
during the initial encode and backfill pass.

This decision is sized for the pre-launch single-box period described in
`docs/environment-buildout-log.md`. When image storage moves to dedicated
hardware, the redundancy question should be reopened rather than inherited: the
reasoning above depends on there being no live revenue traffic and on a
re-acquisition window that a launched site would not tolerate.
