import { apiFetch } from "@/lib/api/client";
import type { SitemapIndexDto } from "@/lib/api/types";

const SITE_URL = process.env.NEXT_PUBLIC_SITE_URL ?? "http://localhost:3000";

// Regenerated daily. Frequent enough that new books are submitted promptly,
// infrequent enough that crawlers are not handed a constantly churning index.
export const revalidate = 86400;

/**
 * Sitemap index.
 *
 * An index rather than a single sitemap because the format caps one file at
 * 50,000 URLs and 50MB. A book catalogue passes that quickly, and a sitemap
 * that exceeds either limit is rejected wholesale — not truncated — so the
 * entire submission is lost.
 *
 * Next's built-in generateSitemaps is not used: it addresses shards by
 * sequential index, which would mean offset pagination into Elasticsearch and
 * hitting max_result_window at 10,000 books. These shards are id ranges
 * instead, so every page stays a cheap bounded query no matter how large the
 * catalogue grows.
 */
export async function GET(): Promise<Response> {
  let index: SitemapIndexDto | null = null;

  try {
    index = await apiFetch<SitemapIndexDto>("/api/sitemap/index", {
      revalidate: 3600,
    });
  } catch {
    // An empty but valid index is better than a 500. A malformed sitemap can
    // cause a crawler to back off from the whole file for days.
  }

  const pageCount =
    index && index.maxId > 0 ? Math.ceil(index.maxId / index.pageSize) : 0;

  const entries: string[] = [];

  for (let page = 0; page < pageCount; page++) {
    entries.push(
      `  <sitemap><loc>${SITE_URL}/sitemaps/products-${page}.xml</loc></sitemap>`,
    );
  }

  const xml = `<?xml version="1.0" encoding="UTF-8"?>
<sitemapindex xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
${entries.join("\n")}
</sitemapindex>`;

  return new Response(xml, {
    headers: {
      "Content-Type": "application/xml; charset=utf-8",
      "Cache-Control": "public, max-age=3600, s-maxage=86400",
    },
  });
}
