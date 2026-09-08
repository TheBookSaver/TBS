import type { Metadata } from "next";
import { cache } from "react";
import Link from "next/link";
import { apiFetch } from "@/lib/api/client";
import type { SearchResponse, SearchResultItem } from "@/lib/api/types";
import { BookCard } from "@/components/BookCard";

const SITE_URL = process.env.NEXT_PUBLIC_SITE_URL ?? "http://localhost:3000";

// Shorter than search: the entire value of this page is that it is current,
// and a stale deals page is worse than none.
export const revalidate = 900;

/**
 * Fetches recent price drops.
 *
 * Wrapped in cache() so generateMetadata and the page body share one request
 * per render rather than querying twice.
 *
 * Failure returns an empty list instead of throwing. This route has no dynamic
 * segments, so Next prerenders it during `next build` — and the frontend image
 * is built in a container where no API is running. Throwing would make the
 * image unbuildable, coupling the frontend build to a live backend. An empty
 * page is produced instead and ISR fills it with real content on the first
 * request after deployment.
 */
const getDeals = cache(async (): Promise<SearchResultItem[]> => {
  try {
    const data = await apiFetch<SearchResponse>(
      "/api/search?sort=BiggestDrop&pageSize=24",
      { revalidate: 900, tags: ["deals"] },
    );

    return data.items.filter((item) => item.priceDropped);
  } catch {
    return [];
  }
});

export async function generateMetadata(): Promise<Metadata> {
  const deals = await getDeals();

  return {
    title: "Book price drops",
    description:
      "Books whose price has recently fallen across merchants in Ireland and the UK. Updated throughout the day.",
    alternates: { canonical: `${SITE_URL}/deals` },
    // An empty deals page has nothing to rank for, and indexing one would be
    // thin content. This matches the rule already applied to zero-result
    // search pages, and it also covers the build-time placeholder before ISR
    // has populated it.
    robots:
      deals.length > 0
        ? { index: true, follow: true }
        : { index: false, follow: true },
  };
}

/**
 * Price-drop landing page.
 *
 * Built on BookDocument.PriceChange, which the price sync already maintains.
 * This is the highest-value page on the site for organic growth: "book deals"
 * has real, recurring search demand, and a page of genuine price drops is the
 * kind of thing people link to and return to — the two signals hardest to earn
 * without an advertising budget.
 *
 * Note the honest framing: PriceChange is measured against the previously
 * indexed value, not a fixed window, so the copy says "since we last checked"
 * and never claims a "lowest in 30 days", which the data cannot support.
 */
export default async function DealsPage() {
  const deals = await getDeals();

  return (
    <div className="mx-auto max-w-7xl px-4 py-8 sm:px-6 lg:px-8">
      <header className="mb-6">
        <h1 className="text-2xl font-semibold text-slate-900">
          Book price drops
        </h1>
        <p className="mt-1 max-w-2xl text-sm text-slate-600">
          Books whose cheapest offer has fallen since we last checked, across
          merchants in Ireland and the UK. Prices change often — always confirm
          on the merchant&apos;s site before buying.
        </p>
      </header>

      {deals.length === 0 ? (
        <p className="rounded-md bg-slate-50 px-4 py-8 text-center text-sm text-slate-600">
          No price drops recorded right now. Check back soon, or{" "}
          <Link href="/search" className="underline hover:no-underline">
            browse the catalogue
          </Link>
          .
        </p>
      ) : (
        <ul className="grid grid-cols-2 gap-x-4 gap-y-8 sm:grid-cols-3 lg:grid-cols-4 xl:grid-cols-5">
          {deals.map((item, index) => (
            <li key={item.id}>
              <BookCard item={item} priority={index < 5} />
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
