/**
 * Search URL construction.
 *
 * Every filter, sort and page change is a URL change, so this is the single
 * place that decides what a search URL looks like. Centralised because the
 * server computes canonical paths and indexability from the same parameter
 * names — if the frontend invented its own spellings, the canonical tag would
 * point at a URL that renders something different.
 */

import type { SearchSort } from "./api/types";

export type SearchParams = {
  q?: string;
  category?: string;
  author?: string;
  publisher?: string;
  minPrice?: number;
  maxPrice?: number;
  sort?: SearchSort;
  page?: number;
};

/** Sort options offered in the UI, in display order. */
export const SORT_OPTIONS: ReadonlyArray<{ value: SearchSort; label: string }> = [
  { value: "Relevance", label: "Relevance" },
  { value: "PriceAsc", label: "Price: low to high" },
  { value: "PriceDesc", label: "Price: high to low" },
  { value: "Newest", label: "Newest" },
  { value: "BiggestDrop", label: "Biggest price drop" },
];

const VALID_SORTS = new Set<string>(SORT_OPTIONS.map((o) => o.value));

/**
 * Parses raw Next.js searchParams into a typed shape.
 *
 * Tolerant by design: unknown sorts fall back to relevance and unparseable
 * numbers are dropped rather than rejected. These URLs are crawled, shared and
 * hand-edited, and an error page for a slightly malformed query would waste
 * crawl budget and lose a visitor who is one keystroke from a good result.
 */
export function parseSearchParams(
  raw: Record<string, string | string[] | undefined>,
): SearchParams {
  const first = (v: string | string[] | undefined): string | undefined =>
    Array.isArray(v) ? v[0] : v;

  const num = (v: string | string[] | undefined): number | undefined => {
    const s = first(v);
    if (s === undefined || s.trim() === "") return undefined;
    const n = Number(s);
    return Number.isFinite(n) ? n : undefined;
  };

  const sortRaw = first(raw.sort);
  const page = num(raw.page);

  return {
    q: first(raw.q)?.trim() || undefined,
    category: first(raw.category) || undefined,
    author: first(raw.author) || undefined,
    publisher: first(raw.publisher) || undefined,
    minPrice: num(raw.minPrice),
    maxPrice: num(raw.maxPrice),
    sort: sortRaw && VALID_SORTS.has(sortRaw) ? (sortRaw as SearchSort) : undefined,
    page: page && page > 0 ? Math.floor(page) : undefined,
  };
}

/**
 * Builds a search URL.
 *
 * Defaults are omitted rather than written out: `?sort=Relevance&page=1`
 * describes the same page as `/search`, and emitting both would create two
 * URLs for one page and split their ranking signals.
 */
export function buildSearchUrl(params: SearchParams): string {
  const qs = new URLSearchParams();

  if (params.q) qs.set("q", params.q);
  if (params.category) qs.set("category", params.category);
  if (params.author) qs.set("author", params.author);
  if (params.publisher) qs.set("publisher", params.publisher);
  if (params.minPrice !== undefined) qs.set("minPrice", String(params.minPrice));
  if (params.maxPrice !== undefined) qs.set("maxPrice", String(params.maxPrice));
  if (params.sort && params.sort !== "Relevance") qs.set("sort", params.sort);
  if (params.page && params.page > 1) qs.set("page", String(params.page));

  const s = qs.toString();
  return s ? `/search?${s}` : "/search";
}

/**
 * Toggles a facet value.
 *
 * Always resets to page 1. Keeping the page number while narrowing the results
 * is a classic faceted-search bug: the user applies a filter and lands on an
 * empty page 7 of a 3-page result set, which reads as "no results".
 */
export function toggleFacet(
  params: SearchParams,
  key: string,
  value: string,
): SearchParams {
  const current = params[key as keyof SearchParams];
  const next = { ...params, page: undefined };

  return {
    ...next,
    [key]: current === value ? undefined : value,
  };
}
