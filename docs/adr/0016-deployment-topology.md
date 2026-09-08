# ADR-0016: Deployment topology — production split by domain, not by tier

- **Status:** Proposed
- **Date:** 2026-08-28
- **Revised:** 2026-09-04 — production split changed from tier-based to
  domain-based; development moved from Proxmox VMs to physical machines.

## Context

Production must be separated from development, and a CI/CD path is needed from
commit to deployment.

The original decision recorded here split production by **tier**: one data VM
holding every datastore, one app VM holding every service. The recurring
question it answered was what belongs in a container and what does not.

That split had a failure characteristic nobody had examined. Losing the single
data VM loses everything, because every service depends on it. The alternative
is to split by **domain** — the feed ingestion pipeline on one host, the public
web tier on the other — so that each host owns the datastores its own services
need and a failure is survivable.

Whether that is an improvement depends entirely on which links cross the
boundary, which required an audit rather than an assumption. See
`docs/service-dependency-map.md`. The audit found that the placement of
ClickHouse B decides the question, because `IClickEventRepository` serves both
the offer lookup and the click record for `/out` — the affiliate redirect that
is the entire revenue mechanism.

Budget is available for three Hetzner dedicated servers.

## Decision

**Development** — each developer runs the full container stack on their own
physical machine. No shared development host, no shared database state.

**Staging** — a dedicated Hetzner box. The only place a release is validated.

**Production** — two Hetzner boxes, split by domain and named for it:

| Box | Datastores | Services |
|---|---|---|
| **backend box** | catalogue PostgreSQL, ClickHouse A, Redpanda | TBS.Services.MerchantFeed, TBS.Services.LakeProcessor, TBS.Services.PriceCollector, TBS.Services.Correlation, TBS.Services.CorrelationSync, TBS.Tools.Migrator, TBS.Services.CoreApi |
| **frontend box** | ClickHouse B, Elasticsearch, user PostgreSQL | TBS.Web.Site, TBS.Web.Api, TBS.Services.ElasticSync, nginx, TBS.Web.Migrations |

**ClickHouse B lives on the frontend box.** This is the load-bearing part of the
decision and the least obvious. ClickHouse B holds `price_entries` and
`click_events`, and `IClickEventRepository` performs both the offer lookup and
the click insert for `/out`. Co-locating it with TBS.Web.Api means the visitor
request path — search, product pages, offers, redirects, clicks — touches only
the frontend box. The cost is that TBS.Services.PriceCollector and TBS.Services.LakeProcessor write
across the boundary instead, on background workers that are watermark-driven and
retryable. A cross-host hop on an ingestion path is recoverable; one on a
redirect is lost commission.

**TBS.Services.ElasticSync runs on the frontend box**, because it reads ClickHouse B and
writes Elasticsearch. On the backend box it would make two cross-box hops rather
than one.

**TBS.Services.CoreApi runs on the backend box**, where its administrative writes land. Its
ClickHouse B and Elasticsearch reads cross the boundary; acceptable because no
visitor is ever waiting on them.

**Networking:** a Hetzner **vSwitch** carries service traffic between the boxes.
**WireGuard** carries operator access — TBS.Admin, TBS.Monitor, SSH, Grafana —
from developer machines. No datastore binds a public interface on either box.

**Stateful services** run in containers but with **host bind mounts**, never
anonymous volumes. The container is disposable; the data directory is not.

**Pipeline:** GitHub Actions builds once → pushes to `ghcr.io` → deploys the
**same image digest** to staging, then production. Never a rebuild per
environment.

**Secrets:** SOPS with age, encrypted in the repository. Decryption keys exist
only on the target hosts.

## Consequences

### Positive

- Developers get isolated environments with no port collisions and no shared
  database state.
- The artefact validated on staging is bit-identical to the one promoted to
  production.
- Database upgrades become deliberate operations — change the image tag, keep the
  data directory.
- Secrets are versioned with the code that uses them, without being readable.

- A backend box outage degrades data freshness rather than availability. Prices
  go stale and the index stops updating, but the site serves and clicks are
  still recorded and attributable.
- Three Hetzner boxes rather than one large one spreads the load that
  `docker-compose.prod.yml` currently allocates on a single host � roughly 26 GB
  of memory limits across ClickHouse A, ClickHouse B, PostgreSQL, Elasticsearch
  and Redpanda.
- No Proxmox to learn or maintain.

### Negative / accepted costs

- **Neither box is redundant.** This buys blast-radius containment, not high
  availability. Losing the frontend box is still a full outage.
- **vSwitch traffic is not encrypted.** It is an isolated VLAN over shared
  infrastructure, not a private wire. Every cross-box link � catalogue
  PostgreSQL reads, ClickHouse B inserts � therefore needs authentication at the
  service, and Elasticsearch currently has none. Addressed in a separate ADR.
- **vSwitch requires MTU 1400.** The default 1500 does not fail cleanly: small
  packets pass and large ones are silently dropped, so a misconfiguration
  presents as intermittently failing ClickHouse batch inserts rather than as a
  connection error.
- Staging is one box and cannot be physically production-shaped. It compensates
  with two Docker networks mirroring the split, so a service reaching a peer it
  should not reach fails there rather than in production. This is a weaker
  guarantee than the original single-shape staging offered, and it is the main
  thing given up by this revision.
- Bind mounts tie a stateful container to a specific host path, so moving a
  service between hosts is a deliberate data migration. ClickHouse B's move to
  the frontend box is exactly such a migration.
- ClickHouse B's write volume has not been measured. It is the one input that
  could invalidate the placement decision, and it should be measured before the
  boxes are provisioned rather than after.
- No self-hosted CI runner is defined now that the Proxmox host is gone. CI must
  not run on either production box.

### Notes

Status is **Proposed** � the architecture is agreed but not yet built. Update to
Accepted once production is running.

The bind-mount rule is the one most often broken under time pressure. An
anonymous volume looks identical until `docker compose down -v` removes it, and
the difference is only ever discovered at the worst moment.

`docs/service-dependency-map.md` records a defect that this topology makes more
likely: `MerchantDirectory` returns an empty dictionary when its load fails, and
`OutController` 404s every redirect when the merchant is missing from it. With
the catalogue database cross-box, that path needs one ten-minutely query to fail.
Fix before cutover.
