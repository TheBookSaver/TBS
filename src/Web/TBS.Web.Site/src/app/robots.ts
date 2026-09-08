import type { MetadataRoute } from "next";

const SITE_URL = process.env.NEXT_PUBLIC_SITE_URL ?? "http://localhost:3000";

/**
 * robots.txt.
 *
 * The disallow list is crawl-budget management, not access control. Everything
 * here is either worthless to index or actively harmful to have crawled, and
 * every request a crawler spends on them is one it does not spend on a book
 * page that could rank.
 */
export default function robots(): MetadataRoute.Robots {
  return {
    rules: [
      {
        userAgent: "*",
        allow: "/",
        disallow: [
          // Affiliate redirects. Each one is a 302 to a third party with no
          // content of its own, and with a large catalogue they would consume
          // an enormous share of crawl budget. They also carry click ids,
          // which have no business in an index.
          "/out/",

          // API surface. JSON responses are not pages, and indexing them
          // creates duplicate, contextless copies of page content.
          "/api/",

          // Internal site search. Google's own guidance is to keep these out:
          // they are unbounded, user-generated URLs of near-zero individual
          // value. The pages still carry noindex; this stops the crawl before
          // it happens rather than after.
          "/search?q=",

          // Account and merchant areas. Nothing behind a login should ever be
          // fetched by a crawler.
          "/account/",
          "/merchant/",
        ],
      },
    ],
    sitemap: `${SITE_URL}/sitemap.xml`,
    host: SITE_URL,
  };
}
