# ADR-0002: Next.js frontend with a .NET backend-for-frontend

- **Status:** Accepted
- **Date:** 2026-08-28

## Context

The Book Saver's growth depends almost entirely on organic search — there is no
advertising budget. The frontend technology therefore has to be judged primarily
on server rendering, caching and SEO tooling, not on developer preference.

Two credible options:

1. **Blazor SSR (.NET 10)** — one runtime, one language, one deployment.
2. **Next.js App Router + a .NET backend-for-frontend** — two runtimes, but the
   strongest server-rendering and caching story available.

An existing internal API (`TBS.Services.CoreApi`) could have been extended instead of adding
a new public API.

## Decision

Next.js (App Router) for the frontend, calling a **new** `TBS.Web.Api` acting as a
backend-for-frontend.

`TBS.Services.CoreApi` remains internal and admin-facing. The public surface is separate.

## Consequences

### Positive

- **Incremental Static Regeneration** fits the workload exactly: millions of
  pages, each changing occasionally. Product pages serve as cached static HTML
  and revalidate on a timer.
- Mature SEO tooling: metadata API, sitemap generation, `next/image`, structured
  data patterns.
- Server Components fetch over loopback, so the API is never publicly exposed.
- The public API surface is separate from the internal admin API, so a change to
  one cannot accidentally widen the other.

### Negative / accepted costs

- **Two runtimes to operate.** Node and .NET both need patching, monitoring and
  version management on a single Debian host.
- A Node build pipeline in CI in addition to the .NET one.
- Type safety across the boundary requires generation (see the OpenAPI client),
  not the compiler.

### Notes

Blazor SSR would have been defensible and cheaper to operate. It was rejected
because organic search is the entire growth channel, and Next.js's caching and
SEO ecosystem is meaningfully ahead. The two-runtime cost was accepted knowingly.
