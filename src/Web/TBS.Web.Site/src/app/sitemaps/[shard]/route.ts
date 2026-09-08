import { apiFetch } from "@/lib/api/client";
import type { SitemapEntryDto } from "@/lib/api/types";

const SITE_URL = process.env.NEXT_PUBLIC_SITE_URL ?? "http://localhost:3000";

export const revalidate = 86400;

/**
 * One shard of the product sitemap, addressed as /sitemaps/products-{n}.xml.
 *
 * The shard number maps to an id range on the API, not an offset, so each file
 * is stable and independently regenerable — a crawler that fetches
 * products-3.xml twice gets the same URLs both times, which offset-based
 * sharding cannot guarantee once the catalogue changes underneath it.
 */
export async function GET(
  _request: Request,
  { params }: { params: Promise<{ shard: string }> },
): Promise<Response> {
  const { shard } = await params;

  const match = /^products-(\d+)\.xml$/.exec(shard);
  if (!match) {
    return new Response("Not found", { status: 404 });
  }

  const page = Number(match[1]);

  let entries: SitemapEntryDto[] = [];

  try {
    entries = await apiFetch<SitemapEntryDto[]>(
      `/api/sitemap/products?page=${page}`,
      { revalidate: 3600 },
    );
  } catch {
    // Serve an empty but well-formed sitemap. A 500 here can make a crawler
    // distrust the whole sitemap set.
  }

  const urls = entries
    .map((entry) => {
      const loc = `${SITE_URL}/book/${escapeXml(entry.slug)}-${entry.id}`;

      // lastmod is omitted rather than faked when unknown. An inaccurate value
      // teaches crawlers to ignore the field, which costs the freshness signal
      // on every URL where it is genuinely useful.
      const lastmod = entry.lastModified
        ? `<lastmod>${new Date(entry.lastModified).toISOString().slice(0, 10)}</lastmod>`
        : "";

      return `  <url><loc>${loc}</loc>${lastmod}</url>`;
    })
    .join("\n");

  const xml = `<?xml version="1.0" encoding="UTF-8"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
${urls}
</urlset>`;

  return new Response(xml, {
    headers: {
      "Content-Type": "application/xml; charset=utf-8",
      "Cache-Control": "public, max-age=3600, s-maxage=86400",
    },
  });
}

/**
 * Escapes XML metacharacters.
 *
 * Slugs are generated and should be safe, but a sitemap containing a raw "&"
 * is invalid XML and is rejected in its entirety — thousands of URLs lost
 * because of one title. Cheap insurance.
 */
function escapeXml(value: string): string {
  return value
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;")
    .replace(/'/g, "&apos;");
}
