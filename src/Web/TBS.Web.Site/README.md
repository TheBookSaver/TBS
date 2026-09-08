# tbs-web-site

Next.js (App Router) frontend for the public The Book Saver site.

## Stack

- Next.js 16 (App Router), server-rendered with ISR
- React 19, TypeScript, Tailwind CSS 4
- API types generated from `TBS.Web.Api`'s OpenAPI document

## Requirements

Node >= 20.9 (see `.node-version`); scaffolded on Node 24 LTS.

## Getting started

```bash
npm install
npm run dev
```

`TBS.Web.Api` must be running for data-driven pages to render. The server-side
client calls `http://127.0.0.1:5000` by default; override with
`TBS_WEB_API_INTERNAL_URL`.

## Regenerating API types

`src/lib/api/schema.d.ts` is generated, never hand-edited. After changing
anything in `TBS.Web.Contracts`:

```bash
# 1. Run TBS.Web.Api in Development and save the document
#    (it is not exposed in production)
dotnet run --project ../TBS.Web.Api --urls http://localhost:5199
curl http://localhost:5199/openapi/v1.json -o ../TBS.Web.Api/openapi.json

# 2. Regenerate
npm run generate:api
```

A contract change the frontend has not adopted then fails the TypeScript build
instead of surfacing as a runtime error in production.

## Rules that must not be broken

- Every filter, sort and page change is a **URL change** producing a
  server-rendered, indexable page. Facet counts come from Elasticsearch
  aggregations, never from client-side filtering of one page of results.
- The **undetected-region** render must be complete and useful. Googlebot
  crawls from addresses with no meaningful region, so that is the version that
  gets indexed. An offer whose `shipsToUser` is `null` must still be shown.
- Merchant **native currency is authoritative**. The `approxAmount` fields are
  indicative only and must be visibly marked as approximate; when null, show
  nothing rather than a stale or invented figure.
- No non-essential cookie may be set before consent is granted.
- Outbound merchant links go through `/out/{productId}/{merchantId}` with
  `rel="nofollow sponsored"`. Never link to a merchant URL directly.
- `apiFetch` with `forwardCookies: true` is always uncached. A personalised
  response must never enter a shared cache.
