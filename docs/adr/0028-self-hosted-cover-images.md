# ADR-0028: Cover images are downloaded, transcoded and self-hosted

- **Status:** Accepted
- **Date:** 2026-09-05

## Context

Cover images are currently **hotlinked**. `cover_image_url` arrives in a merchant
feed, is stored as a nullable string on `CoreProductCandidate`, travels to
`BookDocument.ImageUrl` (stored, `Index(false)`) and is returned verbatim in
`SearchResponse` and `ProductDetailResponse`, with a null-to-placeholder fallback
in `SearchMapper` and `ProductsController`. The visitor's browser fetches the
image directly from the merchant.

That has four defects. Merchant URLs rot and the failure is silent — the image
404s and the page renders a placeholder with nothing alerting anyone. It defeats
ADR-0003, which deliberately denormalises a title/author/image snapshot into
`wishlist_items` for durability; a snapshot pointing at a URL we do not control
is not durable. It surrenders control of dimensions and encoding, and therefore
of Largest Contentful Paint, on a site whose entire acquisition model is organic
search — the same reasoning that drove ADR-0002. And it leaks referrer traffic
to merchants while exposing us to their rate limits and referer blocking.

**This does not contradict ADR-0019.** That ADR put cover images out of scope on
four grounds — archive size, covers for books no merchant carries, weak coverage
of new releases, and murky provenance — and every one of them concerns Open
Library **as a source**. Merchants remain the only source here, exactly as
ADR-0019 requires. What changes is **hosting, not sourcing**. ADR-0019's own
principle supports this: storage is "bounded by what the catalogue actually
renders", and its closing line endorses an approach "sized to the catalogue".
This record exists so the distinction is not re-litigated.

A CDN is separately already owed. ADR-0006 derives region personalisation from
"a CDN-supplied country header", yet no CDN appears in ADR-0016's topology and
none is provisioned.

Scale is the dominant constraint. The projected catalogue is ~100M core products
(consistent with ADR-0021's "tens of millions of editions"), of which perhaps
70M carry a usable cover. Traffic is ~10,000 unique visitors per month.

## Decision

**Merchant feeds remain the only source of cover images.** Unchanged from
ADR-0019.

**Images are downloaded in full, for every product, and re-hosted.** Not lazily
on first request. Acquisition is a **one-time backfill followed by incremental
fetches for new products**. There is no periodic re-fetch: once the bytes are
stored, a merchant URL rotting is no longer our problem, which was the point.

**Each merchant has a configurable inter-request delay** - some hundreds of
milliseconds - so the crawl paces itself and does not hammer, or get blocked by,
merchant image servers. This is politeness pacing between consecutive requests to
the same merchant, not a revisit cadence.

**Backfill is ordered by expected demand**, not arbitrarily. The products most
likely to be viewed acquire covers first, so the site is usable long before the
tail completes - which matters, because the tail is measured in months.

**One service, `TBS.Services.Images`.** Fetch, validation, transcoding and
storage ship as a single service, following ADR-0023's precedent: splitting a
pipeline that shares a cadence, a failure mode and a datastore buys isolation
nobody has needed and costs two deployments, two health surfaces and two sets of
secrets.

**It runs on the backend box.** Image acquisition is ingestion-domain work by
ADR-0016's own logic — it consumes merchant-derived data and no visitor request
path touches it. Storage is a host bind mount, per ADR-0016's rule for stateful
services. Consistent with ADR-0022: no fourth box, no VMs.

**Variants are pre-generated at ingest, never on request.** Three display sizes,
fixed by the page design. On-the-fly and edge resizing are both rejected.

| Variant | Dimensions | Serves |
|---|---|---|
| **Detail** | 400 x 600 | `/book/[slugAndId]` hero cover - the LCP element |
| **Card** | 200 x 300 | `/search` grid (24 items per view) and `/` home rails |
| **Thumb** | 100 x 150 | Wishlist rows, related strips, zero-result recovery block |

The ladder doubles deliberately, so each variant is the DPR-2 source for the tier
below it and a working `srcset` needs only these three stored assets. Size lives
in the URL path; format remains `Accept`-negotiated per the extensionless-URL
rule above. The two axes are independent and do not collide.

The 24-item search grid is the sizing driver: at ~6 columns on a ~1280 px content
column, and at 2 columns on a 390 px viewport, the cover renders ~180 CSS px
either way - Card at DPR 1, Detail at DPR 2. The desktop hero at ~300 CSS px is
therefore served a 400 px asset (1.33x) and is knowingly slightly soft on DPR-2
desktop panels; a 600 px tier was rejected because the storage multiplier applies
to all 70M products while the benefit applies only to views outside the mobile
LCP budget.

These dimensions are **confirmed** by page design.

**Format policy is tiered, matching the delivery split.** A blanket format
choice cannot satisfy both ends of this catalogue: `docs/ui-ux-package-plan-30.08.2026.html`
requires "AVIF/WebP" on the cover because **the cover is the LCP element**, while
70M images make AVIF arithmetically impossible. Both are correct about different
things, so the split follows the one already made for delivery.

| Tier | Scope | Formats |
|---|---|---|
| **Hot set** | The popular subset already destined for a commercial CDN — order thousands to ~50k products | AVIF + WebP + MozJPEG |
| **Long tail** | Everything else | MozJPEG only |

The hot set is affordable precisely because it is small: ~50k products at three
sizes is ~150k AVIF encodes, which is hours rather than the ~45 days on 16
dedicated cores that a full 210M-encode catalogue pass would take. It is also
where LCP is *measurable* — at ~0.002 page views per product per month,
optimising the tail optimises pages nobody loads.

**Long-tail encoder settings:** MozJPEG at quality 80-85, 4:2:0 chroma
subsampling, progressive. MozJPEG is ~5-15% smaller than stock libjpeg, which
narrows but does not close WebP's ~10-20% advantage; the residual gap is
accepted for the tail.

**Implemented with libvips (NetVips), not ImageMagick.** This is the one
decision here settled by measurement rather than argument. ImageMagick links
libjpeg-turbo, where trellis quantisation - the source of most of MozJPEG's
gain - is unreachable at any setting, so Magick.NET cannot satisfy the paragraph
above. libvips' prebuilt binaries are compiled against MozJPEG and cover WebP and
AVIF in the same dependency. On 12 real covers at three variants, q82:

| Stack | Total bytes | ms/encode |
|---|---:|---:|
| Magick.NET (libjpeg-turbo) | 657,357 | 15.55 |
| NetVips (plain JPEG) | 601,125 | 7.05 |
| NetVips (MozJPEG options) | 526,451 | 16.70 |

MozJPEG's own marginal contribution is -12.4%, inside the 5-15% claimed above.
It costs ~1.2x the previous encode time rather than the 2-5x that shelling out to
`cjpeg` would have implied, because libvips' faster resize absorbs most of the
trellis cost. SkiaSharp and MagicScaler were measured too: both are faster
resizers, but neither can encode AVIF and neither can reach MozJPEG without
routing pixels through libvips anyway, which would mean two native stacks for no
size benefit.

Caveats on those numbers, recorded so they are not over-read: n=12, measured on
Windows rather than the Linux deployment target, corpus averaging ~40 KB
originals against the ~80 KB assumed below, and no perceptual quality metric was
taken - so the byte counts compare encoders at equal *settings*, not at equal
visual quality.

**WebP for the long tail is deferred, not rejected.** Promoting it later is a
local re-encode pass over stored originals, not a re-crawl. AVIF for the long
tail is rejected outright on encode cost, and that is not expected to change at
this catalogue size.

**Promotion between tiers is a data-driven operation**, not a code change: a
product entering the hot set gets its additional formats generated from the
retained original.

**Originals are retained.** They are what make the format and size decisions
reversible without re-crawling merchants.

**Delivery is from our own origin.** nginx serving pre-generated variants, with a
commercial CDN reserved for a deliberately selected popular subset if and when
it is wanted. The hybrid matches the demand distribution: at ~0.002 page views
per product per month, a few thousand products carry nearly all real traffic.

**Image URLs carry no format extension.** HTML never names `.jpg` or `.webp`;
nginx selects the stored variant by `Accept`-header content negotiation. When
WebP lands this requires `Vary: Accept`, which fragments a commercial CDN's cache
into two entries per URL — acceptable on a hot set of a few thousand products.

**Re-hosting permission is per merchant.** Merchant records carry a re-hosting
flag. Where a merchant has not granted permission, its image is not stored and
the product falls back to an approved merchant's image for the same work. This
makes product-to-image a **many-candidates-with-a-ranking** relationship rather
than the single `cover_image_url` column that exists today. The selection
algorithm is deliberately not specified here.

## Consequences

### Positive

- Images stop rotting. A merchant changing or removing a URL no longer degrades a
  live page, and `wishlist_items` snapshots become genuinely durable.
- Dimensions and encoding come under our control, so LCP becomes a thing we can
  fix rather than a thing merchants determine.
- Hetzner bandwidth is effectively unmetered, so delivery from our own origin
  costs nothing per gigabyte and cannot be surprised by per-transformation
  billing.
- The per-merchant permission flag makes a legal question explicit and
  enforceable in data rather than implicit in a crawl.
- Retaining originals keeps every downstream format decision reversible.

### Negative / accepted costs

- **Storage is a day-one commitment of roughly 10 TB** — 70M products at ~80 KB
  original plus three JPEG variants. Adding WebP later roughly doubles it. The
  backend box also carries ClickHouse A, two PostgreSQL instances and Redpanda,
  so dedicated storage must be provisioned at the outset rather than when it
  runs out.

  **This figure is under review and is probably far too low.** The first
  measurement against real merchant covers contradicts the ~80 KB assumption it
  rests on. Twelve covers acquired from Dubray Books through the real pipeline:

  | | Assumed here | Measured |
  |---|---:|---:|
  | Original per cover | 80 KB | **289 KB** (max 907 KB) |
  | Originals at 70M | 5.6 TB | **~19.8 TB** |
  | Variants per cover | ~65 KB | 56.7 KB |
  | Variants at 70M | 4.6 TB | ~4.0 TB |

  The variant estimate held - slightly better than predicted, thanks to MozJPEG.
  It is the retained originals that break the budget, at roughly 3.6x the assumed
  size, which would put the real day-one commitment nearer **24 TB than 10 TB**.

  Retaining originals is what makes every later format and size decision
  reversible without re-crawling, so this is not cheaply dropped - the choice is
  between provisioning for it, downscaling originals on ingest and accepting a
  ceiling on future variant sizes, or re-crawling later.

  **Caveat: n=12, one merchant.** Dubray may serve unusually high-resolution
  jackets. This is one measurement against one assumption, not a new commitment.
  Sample several merchants before re-deriving the storage figure.

  **Provisioning is settled by ADR-0029**, which sizes against the ~24 TB figure
  rather than the ~10 TB one above: a single RAID 0 array across four 12 TB
  partitions, 48 TB usable. That accepts total array loss on any single disk
  failure, on the grounds that covers are re-acquirable — but note that the
  per-merchant backfill limit immediately below is what sets the cost of that
  recovery.
- **Backfill duration is set by the largest merchant, not by total throughput.**
  The delay is per merchant, so crawling many merchants concurrently scales fine
  in aggregate: at ~250 ms and 50 merchants in parallel, 70M images is roughly
  four days. But a single merchant supplying K images cannot be crawled faster
  than K x delay, however much parallelism exists elsewhere. One marketplace
  holding 30M covers is ~87 days on its own; 50M is ~145 days. ADR-0021 projects
  exactly that shape - "large marketplaces" - so backfill can plausibly consume
  the entire pre-launch runway. **Measure the per-merchant image distribution
  before committing to a launch date**, and negotiate or measure a lower delay for
  the largest sources.
- **Encoding is a large one-off, then a trickle.** ~210M encode operations for the
  initial pass, roughly 10-14 days on 8 cores, after which only new products are
  encoded. Adding a format later repeats the pass over stored originals.
- **One geography.** This is an origin, not a CDN. Visitors outside Europe get
  slower images, and that is an LCP cost accepted knowingly. The commercial-CDN
  subset is the mitigation when it matters.
- **We are re-hosting rather than hotlinking**, which is a different and stronger
  legal posture. The permission flag bounds the exposure but does not remove the
  need to verify merchant agreements.
- WebP's 10-20% saving is forgone until it is implemented.

### Notes

The reasoning originally offered for self-hosting was that search engine crawlers
would pull most images and make a commercial CDN expensive. That premise does not
hold and is recorded here so it is not relied upon later: page crawling and image
crawling are separate, Googlebot-Image crawls far less aggressively, and a 100M
page site is never crawled in full regardless. At ~120 GB/month of image egress,
bandwidth on a commercial CDN would cost single-digit dollars. Commercial CDN
cost at this scale is driven by **per-image storage** and **per-transformation
billing**, not bandwidth — Cloudflare Images at 70M stored images prices at
roughly $3,500/month, which is what actually disqualifies it. The decision to
self-host stands on unmetered Hetzner bandwidth, on pre-generated variants making
edge transformation unnecessary, and on avoiding a vendor terms question about
serving 70M images.

Sizing inputs, recorded so they can be checked against reality rather than
re-derived: ~70M unique covers, ~80 KB average original, ~4M image requests and
~120 GB egress per month at 10,000 visitors, ~0.002 page views per product per
month.

The ~80 KB figure has since been checked against reality and did not survive:
the first real acquisition run measured ~289 KB average across 12 Dubray covers.
See the storage cost above. The remaining inputs are still unmeasured.

Page design has confirmed the three variant sizes: 400x600, 200x300 and 100x150,
as tabulated in the Decision section. `docs/ui-ux-package-plan-30.08.2026.html`
requires "correct `sizes`" and "explicit dimensions" on the `BookCover`
component, and defines that component in its inventory, but states no pixel
widths anywhere — so the ladder was derived from the 24-item search grid and the
mobile LCP budget, then confirmed rather than read off the design document. The
derivation is recorded above so it can be checked against reality rather than
re-done. This was the last outstanding input; it is now closed.
