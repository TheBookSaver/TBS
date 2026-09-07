# ADR-0028: Cover images are downloaded, transcoded and self-hosted

- **Status:** Proposed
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

**MozJPEG only, initially.** WebP is deferred, not rejected — it remains ~10-20%
smaller than MozJPEG, and that margin is largest at thumbnail sizes, which is the
dominant case. It is deferred because JPEG-only halves both storage and encode
cost, and because keeping originals makes adding it a local re-encode pass rather
than a re-crawl. Encoder settings are MozJPEG at quality 80-85, 4:2:0 chroma
subsampling, progressive.

**AVIF is rejected outright.** Not on browser support, which is now adequate, but
on encode cost: 20-50x slower than JPEG. Roughly 210M encodes for a full
catalogue pass would take ~45 days on 16 dedicated cores, and any later format
change means repeating that pass over stored originals. AVIF is the better format
and does not survive contact with this catalogue size.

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

Page design has not specified the three variant sizes. Nothing can be built until
it does.
